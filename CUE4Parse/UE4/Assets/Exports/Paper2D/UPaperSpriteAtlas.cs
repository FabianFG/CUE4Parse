using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Objects.UObject;

namespace CUE4Parse.UE4.Assets.Exports.Paper2D;

public class UPaperSpriteAtlas : UObject
{
    public IEnumerable<UTexture2D> GetTextures()
    {
        if (Owner is not { } package)
            yield break;

        for (var index = 1; index <= package.ExportMapLength; index++)
        {
            var export = new FPackageIndex(package, index).ResolvedObject;
            if (export?.Outer?.Object is not { IsValueCreated: true } outer || !ReferenceEquals(outer.Value, this))
                continue;

            if (export.IsA<UTexture2D>() && export.TryLoad<UTexture2D>(out var page))
                yield return page;
        }
    }
}
