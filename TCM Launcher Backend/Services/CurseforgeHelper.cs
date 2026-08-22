using System;
using System.Collections.Generic;
using System.Text;
using TCM_Launcher_Backend.Model.Curseforge;

namespace TCM_Launcher_Backend.Services
{
    public static class CurseforgeHelper
    {
        private static readonly HashSet<string> ContentCategorySlugs = new(StringComparer.OrdinalIgnoreCase)
        {
            "world-gen", "world-biomes", "world-ores-resources", "world-structures", "world-dimensions", "world-mobs",
            "technology", "technology-processing", "technology-player-transport", "technology-item-fluid-energy-transport",
            "technology-farming", "technology-energy", "technology-genetics", "technology-automation", "redstone",
            "magic", "storage", "adventure-rpg", "armor-weapons-tools", "mc-food", "mc-addons", "blood-magic",
            "create", "applied-energistics-2", "addons-tinkers-construct", "addons-industrialcraft", "addons-buildcraft",
            "addons-thermalexpansion", "addons-forestry", "twilight-forest", "addons-thaumcraft", "refined-storage",
            "farmers-delight", "horror", "skyblock", "crafttweaker", "kubejs"
        };
        private static readonly HashSet<string> ClientOnlyCategorySlugs = new(StringComparer.OrdinalIgnoreCase)
        {
            "cosmetic", "map-information"
        };
        private static readonly string[] PureClientKeywords = new[]
        {
            "hud", "gui", "tooltip", "optifine", "rubidium", "embeddium", "oculus", "iris", "sodium",
            "shader", "sound physics", "dynamic surroundings", "mouse tweaks", "inventory tweaks",
            "item physics", "custom main menu", "reauth", "jei integration", "neat"
        };
        public static (string client_side, string server_side) ConvertForgeCategoriesToEnviroments(List<string> slugs, string title, string summary)
        {
            string textToSearch = $"{title} {summary}".ToLowerInvariant();

            bool hasContentCategory = slugs.Any(s => ContentCategorySlugs.Contains(s));
            if (hasContentCategory) return ("required", "required");

            if (slugs.Contains("server-utility")) return ("optional", "required");

            bool hasClientCategory = slugs.Any(s => ClientOnlyCategorySlugs.Contains(s));
            if (hasClientCategory) return ("required", "unsupported");
            
            bool matchesClientKeyword = PureClientKeywords.Any(kw => textToSearch.Contains(kw));
            if(matchesClientKeyword) return ("required", "unsupported");

            return ("required", "optional");
        }

    }
}
