using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using TCM_Launcher_Backend.Interfaces;
using TCML_Class_library;

namespace TCM_Launcher_Backend.BackendFunctions
{
    public class SearchModsFunction
    {
        private readonly ILogger<SearchModsFunction> _logger;
        private readonly IModSearchService modSearchService;

        public SearchModsFunction(ILogger<SearchModsFunction> logger, IModSearchService modSearchService)
        {
            _logger = logger;
            this.modSearchService = modSearchService;
        }

        [Function("SearchMods")]
        public async Task<IActionResult> Run([HttpTrigger(AuthorizationLevel.Anonymous, "get", "post")] HttpRequest req)
        {

            string? query = req.Query["query"];
            string? version = req.Query["version"];
            string? loader = req.Query["loader"];
            Enum.TryParse<LoaderType>(loader, out var loaderType);

            _logger.LogInformation($"Started search with query={query}, mcVersion={version}, loader={loaderType}");

            if (string.IsNullOrEmpty(query))
            {
                return new BadRequestObjectResult("Query is required");
            }

            var result = await modSearchService.SearchModsAsync(query, version, loaderType);

            return new OkObjectResult(result);
        }
    }
}
