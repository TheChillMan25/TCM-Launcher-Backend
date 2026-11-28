using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using TCML_Class_library;

namespace TCM_Launcher_Backend.BackendFunctions;

public class ModDetailsFunction
{
    private readonly ILogger<ModDetailsFunction> _logger;
    private readonly IModDetailsService modDetailsService;

    public ModDetailsFunction(ILogger<ModDetailsFunction> logger, IModDetailsService modDetailsService)
    {
        _logger = logger;
        this.modDetailsService = modDetailsService;
    }

    [Function("GetModDetails")]
    public async Task<IActionResult> RunAsync([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req)
    {

        string? query = req.Query["query"];
        string? mcVersion = req.Query["mcVersion"];
        string? sourceText = req.Query["source"];
        string? needDescTxt = req.Query["needDesc"];
        string? modrinthId = req.Query["modrinthId"];
        string? curseforgeId = req.Query["curseforgeId"];
        string? loaderType = req.Query["loader"];
        Enum.TryParse<LoaderType>(loaderType, out var loader);

        _logger.LogInformation($"Getting details with query={query}, mcVersion={mcVersion}");

        bool.TryParse(needDescTxt, out var needDesc);
        Enum.TryParse<ModSource>(sourceText, true, out var modSource);

        if (string.IsNullOrEmpty(query))
        {
            return new BadRequestObjectResult("Query is required");
        }

        ModDetails result = null;
        switch (modSource)
        {
            case ModSource.Modrinth:
                result = await modDetailsService.GetModrinthModDetails(query, modrinthId, curseforgeId, mcVersion, loader);
                break;
            case ModSource.CurseForge:
                result = await modDetailsService.GetCurseforgeModDetails(query, modrinthId, curseforgeId, mcVersion, loader, needDesc);
                break;
        }
        return new OkObjectResult(result);
    }
}