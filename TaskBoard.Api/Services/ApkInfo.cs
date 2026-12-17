using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace TaskBoard.Api.Services;

/// <summary>
/// Lo que dice un APK de sí mismo: su AndroidManifest.xml (XML binario de Android) y los certificados de su
/// bloque de firma. La firma NO se verifica: eso lo hace Android al instalar (ADR 0005).
/// </summary>
public record ApkInfo(
    string Package, int VersionCode, string VersionName, bool Debuggable, IReadOnlyList<string> SignerCertificates)
{
    private const int MaxManifestBytes = 1024 * 1024;

    // Identificadores de los atributos android:*; el texto del nombre puede venir vacío
    private const uint DebuggableId = 0x0101000f, VersionCodeId = 0x0101021b, VersionNameId = 0x0101021c;

    private const int MaxSigningBlockBytes = 10 * 1024 * 1024;
    private const uint SignatureV2 = 0x7109871a, SignatureV3 = 0xf05368c0, SignatureV31 = 0x1b93ad61;

    /// <summary>Lanza <see cref="RuleException"/> si no es un APK completo, firmado con esquema v2 o v3.</summary>
    public static ApkInfo Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var manifest = zip.GetEntry("AndroidManifest.xml");
            if (manifest is null || zip.GetEntry("classes.dex") is null) throw Invalid();

            var signers = ReadSignerCertificates(path);

            // El tamaño declarado puede mentir: se lee como mucho el máximo
            using var stream = manifest.Open();
            var buffer = new byte[MaxManifestBytes + 1];
            var length = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (length > MaxManifestBytes) throw Invalid();

            return Parse(buffer.AsSpan(0, length)) with { SignerCertificates = signers };
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentOutOfRangeException
            or IndexOutOfRangeException or OverflowException or EndOfStreamException)
        {
            throw Invalid();
        }
    }

    private static RuleException Invalid() => new("El archivo no es un APK válido.");

    private static ApkInfo Parse(ReadOnlySpan<byte> xml)
    {
        if (U16(xml, 0) != 0x0003) throw Invalid();

        var strings = new List<string>();
        var resourceIds = new List<uint>();
        string? package = null, versionName = null;
        int? versionCode = null;
        var debuggable = false;

        for (var at = (int)U16(xml, 2); at + 8 <= xml.Length;)
        {
            var type = U16(xml, at);
            var headerSize = U16(xml, at + 2);
            var size = checked((int)U32(xml, at + 4));
            if (size < 8) throw Invalid();
            var chunk = xml.Slice(at, size);

            if (type == 0x0001) strings = Strings(chunk);
            else if (type == 0x0180)
                for (var i = (int)headerSize; i + 4 <= chunk.Length; i += 4) resourceIds.Add(U32(chunk, i));
            else if (type == 0x0102)
            {
                var element = chunk[headerSize..];
                var tag = strings[(int)U32(element, 4)];
                int first = U16(element, 8), each = U16(element, 10), count = U16(element, 12);

                for (var i = 0; i < count; i++)
                {
                    var attribute = element.Slice(first + i * each, 20);
                    var nameIndex = (int)U32(attribute, 4);
                    var id = nameIndex < resourceIds.Count ? resourceIds[nameIndex] : 0;
                    var dataType = attribute[15];
                    var data = U32(attribute, 16);

                    if (tag == "manifest" && id == VersionCodeId) versionCode = checked((int)data);
                    else if (tag == "manifest" && id == VersionNameId && dataType == 0x03) versionName = strings[(int)data];
                    else if (tag == "manifest" && id == 0 && strings[nameIndex] == "package") package = strings[(int)data];
                    else if (tag == "application" && id == DebuggableId) debuggable = data != 0;
                }
            }

            at += size;
        }

        if (package is null || versionCode is not > 0 || string.IsNullOrWhiteSpace(versionName)) throw Invalid();
        return new(package, versionCode.Value, versionName, debuggable, []);
    }

    private static List<string> Strings(ReadOnlySpan<byte> chunk)
    {
        var count = checked((int)U32(chunk, 8));
        var utf8 = (U32(chunk, 16) & 0x100) != 0;
        var start = checked((int)U32(chunk, 20));
        var offsets = U16(chunk, 2);
        var list = new List<string>();

        for (var i = 0; i < count; i++)
        {
            var at = checked(start + (int)U32(chunk, offsets + i * 4));
            if (utf8)
            {
                at += (chunk[at] & 0x80) != 0 ? 2 : 1; // longitud en UTF-16: no hace falta
                int length = chunk[at++];
                if ((length & 0x80) != 0) length = ((length & 0x7f) << 8) | chunk[at++];
                list.Add(Encoding.UTF8.GetString(chunk.Slice(at, length)));
            }
            else
            {
                int length = U16(chunk, at);
                at += 2;
                if ((length & 0x8000) != 0)
                {
                    length = ((length & 0x7fff) << 16) | U16(chunk, at);
                    at += 2;
                }
                list.Add(Encoding.Unicode.GetString(chunk.Slice(at, checked(length * 2))));
            }
        }

        return list;
    }

    /// <summary>
    /// SHA-256 del certificado de cada firmante de todos los bloques v2, v3 y v3.1. Se miran todos porque
    /// Android usa el más nuevo que entienda: comprobar solo uno dejaría colar otro certificado en los demás.
    /// </summary>
    private static List<string> ReadSignerCertificates(string path)
    {
        using var file = File.OpenRead(path);
        var directory = CentralDirectoryOffset(file);

        // Justo antes del directorio central: tamaño | parejas id-valor | tamaño | «APK Sig Block 42»
        if (directory < 32) throw Unsigned();
        var footer = ReadAt(file, directory - 24, 24);
        if (!footer.AsSpan(8).SequenceEqual("APK Sig Block 42"u8)) throw Unsigned();
        var size = BinaryPrimitives.ReadUInt64LittleEndian(footer);
        if (size < 24 || size > MaxSigningBlockBytes || (long)size + 8 > directory) throw Invalid();
        var block = ReadAt(file, directory - (long)size - 8, (int)size + 8);
        if (BinaryPrimitives.ReadUInt64LittleEndian(block) != size) throw Invalid();

        var certificates = new List<string>();
        var pairs = block.AsSpan(8, block.Length - 32);
        while (!pairs.IsEmpty)
        {
            var length = checked((int)BinaryPrimitives.ReadUInt64LittleEndian(pairs));
            var pair = pairs.Slice(8, length);
            if (U32(pair, 0) is SignatureV2 or SignatureV3 or SignatureV31) AddSigners(pair[4..], certificates);
            pairs = pairs[(8 + length)..];
        }

        return certificates.Count > 0 ? certificates : throw Unsigned();
    }

    private static void AddSigners(ReadOnlySpan<byte> scheme, List<string> certificates)
    {
        var signers = Prefixed(ref scheme);
        if (signers.IsEmpty) throw Invalid();
        while (!signers.IsEmpty)
        {
            var signer = Prefixed(ref signers);
            var signedData = Prefixed(ref signer);
            Prefixed(ref signedData); // resúmenes
            var chain = Prefixed(ref signedData);
            // El primero es el del firmante, el que Android compara al actualizar
            certificates.Add(Convert.ToHexString(SHA256.HashData(Prefixed(ref chain))));
        }
    }

    /// <summary>Un campo precedido de su longitud; avanza <paramref name="data"/> hasta el siguiente.</summary>
    private static ReadOnlySpan<byte> Prefixed(ref ReadOnlySpan<byte> data)
    {
        var length = checked((int)U32(data, 0));
        var value = data.Slice(4, length);
        data = data[(4 + length)..];
        return value;
    }

    /// <summary>
    /// Se busca como lo hace Android (el registro final más cercano al final cuyo comentario cuadra), para
    /// que no se le pueda enseñar al servidor un bloque de firma distinto del que verá el móvil.
    /// </summary>
    private static long CentralDirectoryOffset(FileStream file)
    {
        const int record = 22;
        if (file.Length < record) throw Invalid();
        var tail = ReadAt(file, Math.Max(0, file.Length - record - ushort.MaxValue),
            (int)Math.Min(file.Length, record + ushort.MaxValue));

        for (var comment = 0; comment <= tail.Length - record; comment++)
        {
            var at = tail.Length - record - comment;
            if (U32(tail, at) != 0x06054b50 || U16(tail, at + 20) != comment) continue;

            long size = U32(tail, at + 12), offset = U32(tail, at + 16);
            if (offset + size != file.Length - record - comment) throw Invalid();
            return offset;
        }

        throw Invalid();
    }

    private static byte[] ReadAt(FileStream file, long position, int length)
    {
        var buffer = new byte[length];
        file.Seek(position, SeekOrigin.Begin);
        file.ReadExactly(buffer);
        return buffer;
    }

    private static RuleException Unsigned() => new("El APK no está firmado con el esquema v2 o v3.");

    private static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);
    private static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);
}
