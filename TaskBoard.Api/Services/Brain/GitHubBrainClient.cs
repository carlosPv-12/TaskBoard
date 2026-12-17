using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace TaskBoard.Api.Services.Brain;

public record BrainTreeFile(string Path, string Sha, int Size);

public record BrainTree(List<BrainTreeFile> Files, bool Truncated);

public interface IGitHubBrainClient
{
    Task<BrainTree> GetTreeAsync(CancellationToken cancellationToken = default);
    Task<string> GetBlobAsync(string sha, CancellationToken cancellationToken = default);
    /// <summary>Crea un archivo nuevo. Devuelve false si ya existe: nunca se pisa nada.</summary>
    Task<bool> CreateFileAsync(string path, string content, string message, CancellationToken cancellationToken = default);
}

public class GitHubBrainClient(HttpClient http, IOptions<BrainOptions> options) : IGitHubBrainClient
{
    private BrainOptions Options => options.Value;

    private record TreeResponse(List<TreeItem> Tree, bool Truncated);
    private record TreeItem(string Path, string Type, string Sha, int? Size);
    private record BlobResponse(string Content, string Encoding);

    public async Task<BrainTree> GetTreeAsync(CancellationToken cancellationToken = default)
    {
        var url = $"repos/{Options.Repo}/git/trees/{Uri.EscapeDataString(Options.Branch)}?recursive=1";
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), cancellationToken);
        response.EnsureSuccessStatusCode();
        var tree = await response.Content.ReadFromJsonAsync<TreeResponse>(cancellationToken)
            ?? throw new HttpRequestException("GitHub no ha devuelto el árbol.");
        return new(tree.Tree.Where(i => i.Type == "blob").Select(i => new BrainTreeFile(i.Path, i.Sha, i.Size ?? 0)).ToList(),
            tree.Truncated);
    }

    public async Task<string> GetBlobAsync(string sha, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, $"repos/{Options.Repo}/git/blobs/{sha}"), cancellationToken);
        response.EnsureSuccessStatusCode();
        var blob = await response.Content.ReadFromJsonAsync<BlobResponse>(cancellationToken)
            ?? throw new HttpRequestException("GitHub no ha devuelto el archivo.");
        return Encoding.UTF8.GetString(Convert.FromBase64String(blob.Content.Replace("\n", "")));
    }

    public async Task<bool> CreateFileAsync(
        string path, string content, string message, CancellationToken cancellationToken = default)
    {
        var url = $"repos/{Options.Repo}/contents/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}";
        var body = new CreateBody(message, Convert.ToBase64String(Encoding.UTF8.GetBytes(content)), Options.Branch);
        using var response = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) }, cancellationToken);
        // Sin «sha» en la petición, GitHub responde 422 si el archivo ya existe
        if (response.StatusCode == HttpStatusCode.UnprocessableEntity) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    private record CreateBody(
        [property: JsonPropertyName("message")] string Message,
        [property: JsonPropertyName("content")] string Content,
        [property: JsonPropertyName("branch")] string Branch);

    /// <summary>Reintenta los fallos del servidor y no insiste si se ha agotado el límite de GitHub.</summary>
    private async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> create, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = create();
            request.Headers.Authorization = new("Bearer", Options.GitHubToken);
            var response = await http.SendAsync(request, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
                && response.Headers.TryGetValues("x-ratelimit-remaining", out var left) && left.FirstOrDefault() == "0")
            {
                response.Dispose();
                throw new HttpRequestException("Se ha agotado el límite de peticiones de GitHub. Prueba más tarde.");
            }

            if ((int)response.StatusCode < 500 || attempt == 3) return response;
            response.Dispose();
            await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
        }
    }
}
