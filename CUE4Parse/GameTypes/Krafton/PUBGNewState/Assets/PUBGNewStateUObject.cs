using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Exports.Component;
using CUE4Parse.UE4.Assets.Exports.Component.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Engine;
using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Assets.Exports.MovieScene;
using CUE4Parse.UE4.Assets.Exports.Paper2D;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Assets.Exports.UMG;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.PhysicsEngine;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public static class PUBGNewStateUObject
{
    public static void Serialize(UObject obj, FAssetArchive Ar)
    {
        switch (obj)
        {
            case UWidget widget:
                PUBGNewStateWidgets.Read(widget, Ar);
                return;
            case UBorderSlot:
                Ar.Position += 2;
                return;
        }

        if (obj.Flags.HasFlag(EObjectFlags.RF_ClassDefaultObject))
            return;

        switch (obj)
        {
            case UMovieScene or UMovieSceneSection or UMovieSceneTrack or UWidgetAnimation:
                PUBGNewStateWidgets.ReadAnimation((UMovieSceneSignedObject) obj, Ar);
                break;
            case UTexture2D texture:
                Ar.Position += 20;
                texture.ImportedSize = Ar.Read<FIntPoint>();
                break;
            case UTextureCube:
                Ar.Position += 16;
                break;
            case USkeletalMesh:
                Ar.Position += 2;
                break;
            case USkeleton skeleton:
                skeleton.VirtualBoneGuid = Ar.Read<FGuid>();
                break;
            case UStaticMesh:
                Ar.Position += 74;
                break;
            case UBodySetup:
                Ar.Position += 15;
                break;
            case UMaterial:
                Ar.Position += 79;
                break;
            case UMaterialParameterCollection:
                Ar.Position += 16;
                break;
            case UMaterialFunction:
                Ar.Position += 16; // StateId
                Ar.SkipFString(); // Description
                break;
            case UStaticMeshComponent:
                Ar.Position += 46;
                break;
            case USceneComponent:
                Ar.Position += 16;
                break;
            case USCS_Node node:
                _ = Ar.ReadBoolean(); // bIsParentComponentNative
                node.VariableGuid = Ar.Read<FGuid>();
                break;
            case UDataTable:
                Ar.Position += 4;
                break;
            case UWhitezoneMissionCondition:
                Ar.Position += 2 * 4; // Phase and IsInsideWhitezone
                break;
            case UXtrmOutgameTutorialSettings settings:
                settings.ControlPreset = new FTutorialControlPreset(Ar);
                break;
            case UPaperSprite sprite:
                sprite.BakedSourceUV = Ar.Read<FVector2D>();
                sprite.BakedSourceDimension = Ar.Read<FVector2D>();
                Ar.Position += 1;
                sprite.PixelsPerUnrealUnit = Ar.Read<float>();
                Ar.Position += 4;
                break;
        }
    }
}
