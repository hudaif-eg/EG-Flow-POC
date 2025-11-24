using EGFlow.Mapper.Models;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace EGFlow.Mapper.Services;

public interface IMappingConfigLoader
{
    Task<MappingConfiguration?> LoadConfigAsync(string customerId);
}

public class MappingConfigLoader : IMappingConfigLoader
{
    private readonly ILogger<MappingConfigLoader> _logger;
    private readonly string _configPath;

    public MappingConfigLoader(ILogger<MappingConfigLoader> logger)
    {
        _logger = logger;
        _configPath = Path.Combine(AppContext.BaseDirectory, "Configs");
    }

    public async Task<MappingConfiguration?> LoadConfigAsync(string customerId)
    {
        try
        {
            // Load organization-specific mapping config (REQUIRED)
            var configFile = Path.Combine(_configPath, $"{customerId}-mapping.json");

            if (!File.Exists(configFile))
            {
                _logger.LogError("No mapping config found for {CustomerId} at {Path}", 
                    customerId, configFile);
                _logger.LogError("Each organization MUST have a mapping config: {OrgId}-mapping.json", 
                    customerId);
                return null;
            }

            _logger.LogInformation("Using organization-specific mapping for {CustomerId}", customerId);

            var json = await File.ReadAllTextAsync(configFile);
            var config = JsonConvert.DeserializeObject<MappingConfiguration>(json);

            return config;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading mapping config for {CustomerId}", customerId);
            return null;
        }
    }
}