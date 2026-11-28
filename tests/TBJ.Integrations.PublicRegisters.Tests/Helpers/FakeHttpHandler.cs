using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>
/// Scripted <see cref="HttpMessageHandler"/>: dequeues canned responses in
/// order and records every request (method, URI, headers, body) for assertions.
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _routes = new();

    public List<CapturedRequest> Requests { get; } = [];

    public void Enqueue(HttpStatusCode status, string body, string contentType = "application/json")
        => _routes.Enqueue(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, contentType),
        });

    public void EnqueueBytes(HttpStatusCode status, byte[] body, string contentType)
        => _routes.Enqueue(_ =>
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            return new HttpResponseMessage(status) { Content = content };
        });

    public void Enqueue(Func<HttpRequestMessage, HttpResponseMessage> route)
        => _routes.Enqueue(route);

    /// <summary>Enqueues a response factory that re-enqueues itself (repeatable).</summary>
    public void EnqueueRepeat(HttpStatusCode status, string body, string contentType = "application/json")
    {
        Func<HttpRequestMessage, HttpResponseMessage> route = null!;
        route = _ =>
        {
            _routes.Enqueue(route);
            return RepeatResponse(status, body, contentType);
        };
        _routes.Enqueue(route);
    }

    private static HttpResponseMessage RepeatResponse(HttpStatusCode status, string body, string contentType)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, contentType) };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var headers = request.Headers
            .Select(h => $"{h.Key}: {string.Join(",", h.Value)}")
            .ToList();
        if (request.Content?.Headers is { } contentHeaders)
        {
            headers.AddRange(contentHeaders.Select(
                h => $"{h.Key}: {string.Join(",", h.Value)}"));
        }

        Requests.Add(new CapturedRequest(
            request.Method, request.RequestUri?.ToString() ?? string.Empty,
            headers, body));

        if (_routes.Count == 0)
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("no scripted response", Encoding.UTF8, "text/plain"),
            };
        }

        var route = _routes.Dequeue();
        return route(request);
    }

    /// <summary>A captured outbound request.</summary>
    public sealed record CapturedRequest(
        HttpMethod Method, string Uri, IReadOnlyList<string> Headers, string Body);
}
