using JobRadar.Business.Collectors;
using JobRadar.Business.Collectors.JSearch;
using JobRadar.Business.Collectors.LinkedInEmail;
using JobRadar.Business.Classification;
using JobRadar.Business.Eval;
using JobRadar.Business.Llm;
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
        services.AddScoped<JobReprocessService>();
        return services;
    }

    /// <summary>Registers the Gmail LinkedIn-alert collector. Bind GmailOptions separately.</summary>
    public static IServiceCollection AddGmailCollection(this IServiceCollection services)
    {
        services.AddSingleton<GmailAuth>();
        services.AddScoped<IJobCollector, GmailCollector>();
        return services;
    }

    /// <summary>Registers the Application Assistant (Worker only: needs the API key). Bind AgentOptions and LlmOptions separately.</summary>
    public static IServiceCollection AddAgent(this IServiceCollection services)
    {
        services.AddSingleton<Agent.AnthropicAgentModel>();
        services.AddSingleton<Agent.IAgentModel>(sp => sp.GetRequiredService<Agent.AnthropicAgentModel>());
        services.AddSingleton<Agent.IWebSearcher, Agent.AnthropicWebSearcher>();
        services.AddScoped<Agent.AgentRunner>();
        return services;
    }

    /// <summary>Registers the LLM client, classifier and eval. Bind LlmOptions separately.</summary>
    public static IServiceCollection AddLlm(this IServiceCollection services)
    {
        services.AddSingleton<ILlmClient, AnthropicLlmClient>();
        services.AddScoped<JobClassifier>();
        services.AddScoped<ClassificationService>();
        services.AddScoped<EvalService>();
        return services;
    }
}
