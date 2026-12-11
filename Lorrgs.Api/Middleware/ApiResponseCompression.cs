using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace Lorrgs.Api.Middleware;

public static class ApiResponseCompression
{
    /// <summary>
    /// Ranking payloads bundle cached timelines (several MB of repetitive JSON); compression shrinks them
    /// ~14x (Optimal is Brotli quality 4 / gzip 6: ~15 ms for 4.5 MB; Brotli "Fastest" only managed ~6x).
    /// Responses carry no secrets, so compressing over HTTPS does not expose a BREACH-style oracle.
    /// </summary>
    public static IServiceCollection AddApiResponseCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/problem+json"]);
        });
        services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
        services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
        return services;
    }
}
