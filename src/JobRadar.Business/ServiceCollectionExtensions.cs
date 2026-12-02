using JobRadar.Business.Collectors;
using JobRadar.Business.Collectors.JSearch;
using JobRadar.Business.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobRadar.Business;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the JSearch collector and ingest service. Bind JSearchOptions separately.</summary>
    public static IServiceCollection AddJobCollection(this IServiceCollection services)
    {
        services.AddHttpClient<IJobCollector, JSearchCollector>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<JSearchOptions>>().Value;
            http.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            http.DefaultRequestHeaders.Add("x-rapidapi-key", o.ApiKey);
            http.DefaultRequestHeaders.Add("x-rapidapi-host", http.BaseAddress.Host);
        });
        services.AddScoped<JobIngestService>();
        return services;
    }
}
