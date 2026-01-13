namespace AppointmentsApi.Handlers;

public class ApiKeyHandler(IConfiguration _configuration) : DelegatingHandler
{
    private readonly string _apiKey = _configuration["ApiKey"];
    private readonly string _headerName = "x-api-key";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (!request.Headers.Contains(_headerName)) request.Headers.Add(_headerName, _apiKey);

        return base.SendAsync(request, cancellationToken);
    }
}