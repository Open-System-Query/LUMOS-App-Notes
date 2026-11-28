using LUMOS.Sdk;
using LUMOS.UI;
using LUMOS.Core;

namespace LUMOS.App.Notes;

public static class AppModule
{
    public static readonly LumosAppManifest Manifest = new(
        Id: "notes",
        DisplayName: "Notes",
        Version: "1.0.0",
        Category: "Productivity",
        BrandHex: "#C9961A",
        IconGlyph: LumuiDesignTokens.Glyphs.StickyNote,
        RequiredPermissions: [LumosPermission.StorageFiles]);

    public static void Register() =>
        LumosAppRegistry.Register(Manifest, static (ctx, _) => new LumosNotesApp(ctx));
}
