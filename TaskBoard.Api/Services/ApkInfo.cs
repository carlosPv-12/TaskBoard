using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace TaskBoard.Api.Services;

/// <summary>Lo que dice un APK de sí mismo, leído de su AndroidManifest.xml (XML binario de Android).</summary>
public record ApkInfo(string Package, int VersionCode, string VersionName, bool Debuggable)
{
    private const int MaxManifestBytes = 1024 * 1024;

    // Identificadores de los atributos android:*; el texto del nombre puede venir vacío
    private const uint DebuggableId = 0x0101000f, VersionCodeId = 0x0101021b, VersionNameId = 0x0101021c;

    /// <summary>Lanza <see cref="RuleException"/> si no es un APK completo y firmado.</summary>
    public static ApkInfo Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var manifest = zip.GetEntry("AndroidManifest.xml");
            if (manifest is null || zip.GetEntry("classes.dex") is null) throw Invalid();

            // Sin firma, el móvil no lo instala
            var jarSigned = zip.Entries.Any(e => e.FullName.StartsWith("META-INF/", StringComparison.Ordinal)
                && (e.FullName.EndsWith(".RSA") || e.FullName.EndsWith(".EC") || e.FullName.EndsWith(".DSA")));
            if (!jarSigned && !HasSigningBlock(path)) throw new RuleException("El APK no está firmado.");

            // El tamaño declarado puede mentir: se lee como mucho el máximo
            using var stream = manifest.Open();
            var buffer = new byte[MaxManifestBytes + 1];
            var length = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (length > MaxManifestBytes) throw Invalid();

            return Parse(buffer.AsSpan(0, length));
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
        return new(package, versionCode.Value, versionName, debuggable);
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

    /// <summary>Firma v2 o posterior: un bloque justo antes del directorio central del ZIP.</summary>
    private static bool HasSigningBlock(string path)
    {
        using var file = File.OpenRead(path);
        var tail = new byte[(int)Math.Min(file.Length, 65_557)];
        file.Seek(-tail.Length, SeekOrigin.End);
        file.ReadExactly(tail);

        var end = tail.AsSpan().LastIndexOf("PK\u0005\u0006"u8);
        if (end < 0 || end + 20 > tail.Length) return false;
        var directory = U32(tail, end + 16);
        if (directory < 16 || directory > file.Length) return false;

        var magic = new byte[16];
        file.Seek(directory - 16, SeekOrigin.Begin);
        file.ReadExactly(magic);
        return magic.AsSpan().SequenceEqual("APK Sig Block 42"u8);
    }

    private static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);
    private static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);
}
