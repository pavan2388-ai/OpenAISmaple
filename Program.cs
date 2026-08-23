using System.Net.Http.Headers;
using System.Net;
using System.Net.Sockets;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
// Add API controllers for proxy endpoints
builder.Services.AddControllers();

// Llama / HF typed HttpClient and client service
builder.Services.AddHttpClient<SampleAI.Services.LlamaClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Llama:BaseUrl"] ?? "http://localhost:11434");
    var apiKey = builder.Configuration["Llama:ApiKey"];
    if (!string.IsNullOrEmpty(apiKey))
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
})
// Configure proxy behavior conditionally based on configuration.
// Priority: explicit Llama:Proxy setting -> Llama:UseSystemProxy (true/false) -> default to no proxy.
    .ConfigurePrimaryHttpMessageHandler(() =>
    {
        // Detect whether BaseUrl is loopback/localhost so we can bypass proxy for local Llama server.
        var baseUrl = builder.Configuration["Llama:BaseUrl"];
        var isLocalHost = false;
        if (!string.IsNullOrEmpty(baseUrl))
        {
            try
            {
                var u = new Uri(baseUrl);
                isLocalHost = u.IsLoopback || string.Equals(u.Host, "localhost", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                // ignore parse errors and assume not localhost
            }
        }

        // Use SocketsHttpHandler and a ConnectCallback that prefers IPv4 addresses.
        // This forces the outgoing TCP connection to use an IPv4 endpoint first which can
        // work around environments where DNS returns only AAAA records or IPv6 connectivity is broken.
        var socketsHandler = new SocketsHttpHandler();

        var proxyUrl = builder.Configuration["Llama:Proxy"]; // explicit proxy URI
        var useSystemProxy = builder.Configuration["Llama:UseSystemProxy"]; // "true"/"false"

        // If target is localhost/loopback, do not use proxy even if configured.
        if (!string.IsNullOrEmpty(proxyUrl) && !isLocalHost)
        {
            socketsHandler.UseProxy = true;
            socketsHandler.Proxy = new WebProxy(proxyUrl);
            var proxyUser = builder.Configuration["Llama:Proxy:Username"];
            var proxyPass = builder.Configuration["Llama:Proxy:Password"];
            if (!string.IsNullOrEmpty(proxyUser))
                socketsHandler.Proxy.Credentials = new NetworkCredential(proxyUser, proxyPass ?? string.Empty);
        }
        else if (string.Equals(useSystemProxy, "true", StringComparison.OrdinalIgnoreCase) && !isLocalHost)
        {
            socketsHandler.UseProxy = true;
            socketsHandler.Proxy = WebRequest.DefaultWebProxy;
            socketsHandler.DefaultProxyCredentials = CredentialCache.DefaultNetworkCredentials;
        }
        else
        {
            socketsHandler.UseProxy = false;
        }

        socketsHandler.ConnectCallback = async (context, token) =>
        {
            // Resolve host addresses and prefer IPv4 (AddressFamily.InterNetwork).
            var host = context.DnsEndPoint.Host;
            var port = context.DnsEndPoint.Port;

            System.Net.IPAddress[] addresses;
            try
            {
                addresses = await Dns.GetHostAddressesAsync(host);
            }
            catch
            {
                // Let SocketsHttpHandler throw the original failure if DNS fails
                throw;
            }

            // Order addresses: IPv4 first, then IPv6
            var ordered = addresses.OrderBy(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 0 : 1);

            Exception? lastEx = null;
            foreach (var ip in ordered)
            {
                var socket = new System.Net.Sockets.Socket(ip.AddressFamily, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)
                {
                    NoDelay = true
                };

                try
                {
                    using var registration = token.Register(() => socket.Dispose());
                    await socket.ConnectAsync(new IPEndPoint(ip, port), token);
                    // Wrap the connected socket into a NetworkStream and return as Stream
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                    socket.Dispose();
                    // try next address
                }
            }

            // If none succeeded, throw the last exception to surface the error
            throw lastEx ?? new SocketException((int)SocketError.HostNotFound);
        };

        return socketsHandler;
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

// Map controller routes (proxy) and Razor Pages
app.MapControllers();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
