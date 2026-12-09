using UnityEditor;
using Overpower.Data;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>Reads the kit and item names, and each item's shop page, from the catalogues in the project. The page comes from the item asset, so a
    /// renamed or added page shows up here without a change.</summary>
    public static class ProjectKitNames
    {
        public static KitNames Load()
        {
            var names = new KitNames();
            foreach (string guid in AssetDatabase.FindAssets("t:KitCatalogue"))
            {
                var catalogue = AssetDatabase.LoadAssetAtPath<KitCatalogue>(AssetDatabase.GUIDToAssetPath(guid));
                if (catalogue == null) continue;
                foreach (KitDefinition kit in catalogue.Kits)
                    if (kit != null && !names.Kits.ContainsKey(kit.Id)) names.Kits[kit.Id] = kit.DisplayName;
                break;
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ItemCatalogue"))
            {
                var catalogue = AssetDatabase.LoadAssetAtPath<ItemCatalogue>(AssetDatabase.GUIDToAssetPath(guid));
                if (catalogue == null) continue;
                foreach (ItemDefinition item in catalogue.Items)
                    if (item != null && !names.Items.ContainsKey(item.Id))
                        names.Items[item.Id] = new ItemInfo { Name = item.DisplayName, Page = item.Category.ToString(), PageOrder = (int)item.Category };
                break;
            }
            return names;
        }
    }
}
