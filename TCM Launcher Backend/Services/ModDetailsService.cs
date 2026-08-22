using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
using System.Text.RegularExpressions;
using TCM_Launcher_Backend.Model.Curseforge;
using TCM_Launcher_Backend.Model.Modrinth;
using TCML_Class_library;

namespace TCM_Launcher_Backend.Services
{
    public class ModDetailsService : IModDetailsService
    {
        private readonly HttpClient client;
        private readonly IConfiguration configuration;
        private readonly IMemoryCache cache;

        public ModDetailsService(HttpClient httpClient, IConfiguration configuration, IMemoryCache cache)
        {
            this.client = httpClient;
            this.configuration = configuration;
            this.cache = cache;
        }

        public async Task<ModDetails?> GetCurseforgeModDetails(string procjectId, string? modrinthId, string? curseforgeId, string version, bool needDesc = true)
        {
            string cacheKey = $"details_{procjectId.ToLower().Trim()}_{version}";

            if (cache.TryGetValue(cacheKey, out ModDetails? cachedResult))
            {
                return cachedResult;
            }
            string url = $"https://api.curseforge.com/v1/mods/{Uri.EscapeDataString(procjectId)}";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                string apiKey = Environment.GetEnvironmentVariable("CURSEFORGE_API_KEY");
                if (!string.IsNullOrEmpty(apiKey))
                {
                    request.Headers.Add("x-api-key", apiKey);
                }

                var response = await client.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    string actualCurseforgeId = !string.IsNullOrEmpty(curseforgeId) ? curseforgeId : procjectId;
                    var versionsTask = GetCombinedModVersions(modrinthId, actualCurseforgeId, version);
                    var descriptionTask = needDesc ? GetCurseforgeModDescription(procjectId) : Task.FromResult(string.Empty);
                    using var stream = await response.Content.ReadAsStreamAsync();
                    var wrapper = await JsonSerializer.DeserializeAsync<CurseforgeResponse<CurseforgeHit>>(stream);
                    var curseforgeDetails = wrapper?.Data;
                    if (curseforgeDetails == null) return null;
                    List<string> catSlugs = curseforgeDetails.Categories.Select(c => c.Slug).ToList();
                    var enviroments = CurseforgeHelper.ConvertForgeCategoriesToEnviroments(catSlugs, curseforgeDetails.Name, curseforgeDetails.Summary);
                    await Task.WhenAll(versionsTask, descriptionTask);
                    var details = new ModDetails
                    {
                        Id = curseforgeDetails.Id.ToString(),
                        Title = curseforgeDetails.Name,
                        Source = ModSource.CurseForge,
                        Summary = curseforgeDetails.Summary,
                        IconUrl = curseforgeDetails.Logo.Url,
                        Author = curseforgeDetails.Authors.FirstOrDefault()?.Name ?? "Unkown",
                        DownloadCount = curseforgeDetails.DownloadCount,
                        Client_Side = enviroments.client_side,
                        Server_Side = enviroments.server_side,
                        Categories = curseforgeDetails.Categories.Select(c => c.Name).ToList(),
                        Versions = versionsTask.Result,
                        Description = descriptionTask.Result,
                    };

                    var cacheOptions = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5));
                    cache.Set(cacheKey, details, cacheOptions);
                    
                    return details;
                }
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return null;
            }

        }
        private async Task<List<ModVersion>> GetCurseforgeModVersions(string projectId, string version)
        {
            string url = $"https://api.curseforge.com/v1/mods/{Uri.EscapeDataString(projectId)}/files?gameVersion={Uri.EscapeDataString(version)}&modLoaderType=1";

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                string apiKey = Environment.GetEnvironmentVariable("CURSEFORGE_API_KEY");
                if (!string.IsNullOrEmpty(apiKey))
                {
                    request.Headers.Add("x-api-key", apiKey);
                }

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync();
                    var filesResponse = await JsonSerializer.DeserializeAsync<CurseforgeFiles>(stream);

                    if (filesResponse?.Data == null) return new List<ModVersion>();

                    var universalVersions = filesResponse.Data.Select(f => new ModVersion
                    {
                        Id = f.Id.ToString(),
                        Name = f.DisplayName,
                        ProjectId = f.ModId.ToString(),
                        VersionNumber = f.FileName,
                        Source = ModSource.CurseForge,
                        VersionType = f.ReleaseType == 1 ? "release" : f.ReleaseType == 2 ? "beta" : "alpha",
                        Downloads = f.DownloadCount,
                        Files = new List<ModFile>
                {
                    new ModFile
                    {
                        Url = f.DownloadUrl,
                        FileName = f.FileName,
                        Size = f.FileLength,
                        Primary = true
                    }
                },
                        Dependencies = f.Dependencies?.Select(d => new ModDependency
                        {
                            ProjectId = d.ModId.ToString(),
                            DependencyType = d.RelationType == 3 ? "required" : d.RelationType == 2 ? "optional" : "embedded"
                        }).ToList() ?? new List<ModDependency>()
                    }).ToList();

                    return universalVersions;
                }
                return new List<ModVersion>();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return new List<ModVersion>();
            }
        }
        private async Task<string> GetCurseforgeModDescription(string projectId)
        {
            string url = $"https://api.curseforge.com/v1/mods/{Uri.EscapeDataString(projectId)}/description";

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                string apiKey = Environment.GetEnvironmentVariable("CURSEFORGE_API_KEY");
                if (!string.IsNullOrEmpty(apiKey))
                {
                    request.Headers.Add("x-api-key", apiKey);
                }

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync();
                    var wrapper = await JsonSerializer.DeserializeAsync<CurseforgeResponse<string>>(stream);
                    string htmlContent = wrapper?.Data ?? string.Empty;

                    var config = new ReverseMarkdown.Config
                    {
                        Tags = { Unknown = ReverseMarkdown.Config.UnknownTagsOption.Drop },
                        GithubFlavored = true
                    };

                    var converter = new ReverseMarkdown.Converter(config);
                    string markdownContent = converter.Convert(htmlContent);

                    return markdownContent;
                }
                return string.Empty;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return string.Empty;
            }
        }

        public async Task<ModDetails?> GetModrinthModDetails(string procjectId, string? modrinthId, string? curseforgeId, string version)
        {
            string cacheKey = $"details_{procjectId.ToLower().Trim()}_{version}";

            if(cache.TryGetValue(cacheKey, out ModDetails? cachedResult))
            {
                return cachedResult;
            }

            string actualModrinthId = !string.IsNullOrEmpty(modrinthId) ? modrinthId : procjectId;
            var versionsTask = GetCombinedModVersions(modrinthId ?? procjectId, curseforgeId, version);
            var authorTask = GetModrinthAuthorAsync(procjectId);
            string url = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(procjectId)}";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                string uAHeader = Environment.GetEnvironmentVariable("MODRINTH_USERAGENT_HEADER");
                if (!string.IsNullOrEmpty(uAHeader))
                {
                    request.Headers.UserAgent.ParseAdd(uAHeader);
                }

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync();
                    var modrinthDetails = JsonSerializer.Deserialize<ModrinthDetails>(stream);
                    await Task.WhenAll(versionsTask, authorTask);
                    var details = new ModDetails
                    {
                        Id = modrinthDetails.ProjectId,
                        Title = modrinthDetails.Title,
                        Author = authorTask.Result,
                        Categories = modrinthDetails.Categories,
                        Client_Side = modrinthDetails.ClientSide,
                        Server_Side = modrinthDetails.ServerSide,
                        DownloadCount = modrinthDetails.Downloads,
                        Source = ModSource.Modrinth,
                        Description = modrinthDetails.Body,
                        IconUrl = modrinthDetails.IconUrl,
                        Summary = modrinthDetails.Description,
                        Versions = versionsTask.Result,
                    };

                    var cacheOptions = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5));
                    cache.Set(cacheKey, details, cacheOptions);

                    return details;
                }
                return null;

            }
            catch(Exception ex)
            {
                Console.WriteLine(ex);
                return null;
            }
        }
        private async Task<List<ModVersion>> GetModrinthModVersions(string procjectId, string version)
        {
            string rawVersion = $"[\"{version}\"]";
            string encodedVersion = $"game_versions={Uri.EscapeDataString(rawVersion)}";
            string encodedLoaders = $"loaders={Uri.EscapeDataString("[\"forge\"]")}";
            string url = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(procjectId)}/version?{encodedVersion}&{encodedLoaders}&include_changelog=false";

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                string uAHeader = Environment.GetEnvironmentVariable("MODRINTH_USERAGENT_HEADER");
                if (!string.IsNullOrEmpty(uAHeader))
                {
                    request.Headers.UserAgent.ParseAdd(uAHeader);
                }

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync();
                    var modrinthVersions = JsonSerializer.Deserialize<List<ModrinthVersion>>(stream);
                    if(modrinthVersions == null) return new List<ModVersion>();
                    var universalVersions = modrinthVersions.Select(v => new ModVersion
                    {
                        Id = v.Id,
                        Name = v.Name,
                        ProjectId = v.ProjectId,
                        VersionNumber = v.VersionNumber,
                        VersionType = v.VersionType,
                        Source = ModSource.Modrinth,
                        Downloads = v.Downloads,
                        Files = v.Files.Select(f => new ModFile
                        {
                            Url = f.Url,
                            Primary = f.Primary,
                            FileName = f.FileName,
                            Size = f.Size
                        }).ToList(),
                        Dependencies = v.Dependencies.Select(d => new ModDependency
                        {
                            VersionId = d.VersionId,
                            ProjectId = d.ProjectId,
                            FileName = d.FileName,
                            DependencyType = d.DependencyType
                        }).ToList()
                    }).ToList();
                    return universalVersions;
                }
                return new List<ModVersion>();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return new List<ModVersion>();
            }
        }
        private async Task<string> GetModrinthAuthorAsync(string projectId)
        {
            string url = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(projectId)}/members";
            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                string uAHeader = Environment.GetEnvironmentVariable("MODRINTH_USERAGENT_HEADER");
                if (!string.IsNullOrEmpty(uAHeader))
                {
                    request.Headers.UserAgent.ParseAdd(uAHeader);
                }

                var response = await client.SendAsync(request);
                if (response.IsSuccessStatusCode)
                {
                    using var stream = await response.Content.ReadAsStreamAsync();
                    var members = await JsonSerializer.DeserializeAsync<List<ModrinthMember>>(stream);
                    return members?.FirstOrDefault()?.User?.Username ?? "Unknown";
                }
            }
            catch
            {
            }
            return "Unknown";
        }
        public async Task<List<ModVersion>?> GetCombinedModVersions(string? modrinthId, string? curseforgeId, string mcVersion)
        {
            Task<List<ModVersion>> modrinthTask = !string.IsNullOrEmpty(modrinthId)
                ? GetModrinthModVersions(modrinthId, mcVersion)
                : Task.FromResult(new List<ModVersion>());

            Task<List<ModVersion>> curseforgeTask = !string.IsNullOrEmpty(curseforgeId)
                ? GetCurseforgeModVersions(curseforgeId, mcVersion)
                : Task.FromResult(new List<ModVersion>());

            await Task.WhenAll(modrinthTask, curseforgeTask);

            List<ModVersion> combinedVersions = MergeVersions(modrinthTask.Result, curseforgeTask.Result);

            return combinedVersions;
        }
        private List<ModVersion> MergeVersions(List<ModVersion> modrinthVersions, List<ModVersion> curseforgeVersions)
        {
            var mergedList = new List<ModVersion>(modrinthVersions ?? new List<ModVersion>());

            if (curseforgeVersions == null || !curseforgeVersions.Any())
                return mergedList;

            foreach (var cfVersion in curseforgeVersions)
            {
                var cfFile = cfVersion.Files.FirstOrDefault();
                string cfFileName = cfFile?.FileName ?? "";
                long cfFileSize = cfFile?.Size ?? 0;
                string cfNormVersion = NormalizeVersionString(cfVersion.VersionNumber, cfFileName);

                bool isDuplicate = mergedList.Any(mrVersion =>
                {
                    var mrFile = mrVersion.Files.FirstOrDefault();
                    string mrFileName = mrFile?.FileName ?? "";
                    long mrFileSize = mrFile?.Size ?? 0;
                    string mrNormVersion = NormalizeVersionString(mrVersion.VersionNumber, mrFileName);

                    if (!string.IsNullOrEmpty(cfFileName) &&
                        string.Equals(cfFileName, mrFileName, StringComparison.OrdinalIgnoreCase)) return true;

                    if (cfFileSize > 0 && cfFileSize == mrFileSize && cfNormVersion == mrNormVersion) return true;

                    if (!string.IsNullOrWhiteSpace(cfNormVersion) && cfNormVersion == mrNormVersion) return true;

                    return false;
                });

                if (!isDuplicate)
                {
                    mergedList.Add(cfVersion);
                }
            }

            return mergedList
                .OrderByDescending(v => ParseVersionNumber(v.VersionNumber, v.Name))
                .ToList();
        }


        private string NormalizeVersionString(string versionNumber, string fallbackName)
        {
            string target = !string.IsNullOrWhiteSpace(versionNumber) ? versionNumber : fallbackName;
            if (string.IsNullOrWhiteSpace(target)) return string.Empty;

            string normalized = target.ToLowerInvariant();

            normalized = normalized.Replace(".jar", "")
                                   .Replace("(forge)", "")
                                   .Replace("(fabric)", "")
                                   .Replace("[forge]", "")
                                   .Replace("[fabric]", "")
                                   .Replace("-forge", "")
                                   .Replace("-fabric", "")
                                   .Trim();

            if (normalized.StartsWith("v") && normalized.Length > 1 && char.IsDigit(normalized[1]))
            {
                normalized = normalized.Substring(1);
            }

            var cleanChars = normalized.Where(c => char.IsDigit(c) || c == '.' || c == '-').ToArray();
            return new string(cleanChars).Trim('-');
        }

        public static List<ModVersion> SortBySemanticVersion(List<ModVersion> versions)
        {
            return versions
                .OrderByDescending(v => ParseVersionNumber(v.VersionNumber, v.Name))
                .ToList();
        }

        private static Version ParseVersionNumber(string? versionNumber, string? fallbackName)
        {
            string raw = !string.IsNullOrWhiteSpace(versionNumber) ? versionNumber : (fallbackName ?? "");
            if (string.IsNullOrWhiteSpace(raw)) return new Version(0, 0);

            var match = Regex.Match(raw, @"\d+(\.\d+)+");
            if (match.Success)
            {
                var parts = match.Value.Split('.');

                int major = parts.Length > 0 && int.TryParse(parts[0], out int p0) ? p0 : 0;
                int minor = parts.Length > 1 && int.TryParse(parts[1], out int p1) ? p1 : 0;
                int build = parts.Length > 2 && int.TryParse(parts[2], out int p2) ? p2 : 0;
                int revision = parts.Length > 3 && int.TryParse(parts[3], out int p3) ? p3 : 0;

                return new Version(major, minor, build, revision);
            }

            return new Version(0, 0);
        }
    }
}
