using TCML_Class_library;

namespace TCM_Launcher_Backend
{
    public interface IModDetailsService
    {
        Task<(List<ModVersion> modrinthVersions, List<ModVersion> curseforgeVersions)> GetCombinedModVersions(string? modrinthId, string? curseforgeId, string mcVersion, LoaderType loader);
        Task<ModDetails?> GetModrinthModDetails(string procjectId, string modrinthId, string curseforgeId, string version, LoaderType loader);
        Task<ModDetails?> GetCurseforgeModDetails(string procjectId, string modrinthId, string curseforgeId, string version, LoaderType loader, bool needDesc = true);
    }
}
