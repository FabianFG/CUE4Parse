using CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Exports.Component;
using CUE4Parse.UE4.Assets.Exports.Component.Lights;
using CUE4Parse.UE4.Assets.Exports.Component.SkeletalMesh;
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
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Objects.Engine.Curves;
using CUE4Parse.UE4.Objects.Particles;
using CUE4Parse.UE4.Objects.PhysicsEngine;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public static class PUBGNewStateUObject
{
    public static void Serialize(UObject obj, FAssetArchive Ar)
    {
        switch (obj)
        {
            case UWidget widget:
                PUBGNewStateWidgets.Serialize(widget, Ar);
                return;
            case UBorderSlot or UScaleBoxSlotData:
                Ar.Position += 2;
                return;
        }

        if (obj.Flags.HasFlag(EObjectFlags.RF_ClassDefaultObject))
        {
            // To keep it simple
            switch (obj.Class?.Super?.Name.Text)
            {
                case "XtrmItemExplosionEffect":
                    Ar.Position += 13;
                    break;
                case "XtrmExplosionDamageType":
                    Ar.Position += 4;
                    break;
                case "NSCharacterSelector":
                    Ar.Position += 5;
                    break;
                case "XtrmParticle":
                    Ar.Position += 13;
                    break;
            }
            return;
        }

        switch (obj)
        {
            case NSFactionDataAsset:
                Ar.SkipFString();
                _ = new FText(Ar);
                Ar.Position += 4;
                break;
            case UCharacterMeshComponent:
                Ar.Position += 58;
                break;
            case UBoxComponent or USphereComponent:
                Ar.Position += 38;
                break;
            case UPointLightComponent or UDirectionalLightComponent:
                Ar.Position += 56;
                break;
            case UAkComponent:
                Ar.Position += 28;
                break;
            case USkeletalMeshComponent:
                Ar.Position += 50;
                break;
            case UParticleSystemComponent:
                Ar.Position += 86;
                break;
            case UParticleSystem:
                Ar.Position += 117;
                break;
            case UParticleModule module:
                PUBGNewStateParticles.SerializeModule(module, Ar);
                break;
            case UParticleSpriteEmitter:
                Ar.Position += 17;
                break;
            case UParticleLODLevel:
                Ar.Position += 8;
                break;
            case UDistributionFloatParticleParameter:
                Ar.Position += 21;
                break;
            case UDistributionFloatConstant or UCurveFloat:
                Ar.Position += 4;
                break;
            case UDistributionFloatUniform:
                Ar.Position += 8;
                break;
            case UDistributionVectorParticleParameter:
                Ar.Position += 61;
                break;
            case UDistributionVectorConstant:
                Ar.Position += 13;
                break;
            case UDistributionVectorUniform:
                Ar.Position += 25;
                break;
            case UDistributionVectorConstantCurve:
                Ar.Position += 1;
                break;
            case UNSKeychainSkinData:
                Ar.Position += 20;
                break;
            case UNSSkinData:
                Ar.Position += 8;
                break;
            case UCanvasPanelSlotData:
                Ar.Position += 8;
                break;
            case UMovieScene or UMovieSceneSection or UMovieSceneTrack or UWidgetAnimation:
                PUBGNewStateWidgets.SerializeAnimation((UMovieSceneSignedObject) obj, Ar);
                break;
            case UTexture2D texture:
                Ar.Position += 20;
                texture.ImportedSize = Ar.Read<FIntPoint>();
                break;
            case UTextureCube:
                Ar.Position += 16;
                break;
            case UTextureRenderTarget2D:
                Ar.Position += 17;
                break;
            case UAnimNotify_SpawnParticleCrate:
                Ar.Position += 68;
                break;
            case UAnimCompress_BitwiseCompressOnly or UAnimCompress_RemoveLinearKeys:
                Ar.SkipFString(); // Compression description
                Ar.Position += 3; // Translation, rotation and scale formats
                if (obj is UAnimCompress_RemoveLinearKeys)
                    Ar.Position += 28;
                if (obj is UAnimCompress_PerTrackCompression)
                    Ar.Position += 56;
                break;
            case UAnimMontage montage:
                montage.RateScale = Ar.Read<float>();
                Ar.Position += 29;
                break;
            case UAnimSequence sequence:
                sequence.RateScale = Ar.Read<float>();
                sequence.NumFrames = Ar.Read<int>();
                Ar.Position += 23;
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
            case UInGameMissionDataAsset:
                Ar.Position += 4; // Mission ID
                _ = new FText(Ar);
                _ = new FText(Ar);
                break;
            case UEventMissionItemDataAsset:
                Ar.SkipFString();
                Ar.SkipFString();
                Ar.Position += 4;
                break;
            case UWeaponItemDataAsset:
                Ar.Position += 4;
                _ = new FText(Ar); // Short description
                if (obj is UDroneItemDataAsset or UDeployableItemDataAsset or UThrowableItemDataAsset or UMeleeItemDataAsset)
                    Ar.Position += 4;
                break;
            case UWeaponAttachmentItemDataAsset or UWeaponAttachmentBulletDataAsset or UBPBoostItemDataAsset:
                Ar.Position += 4;
                break;
            case UVehicleSpecialEffectData:
                Ar.SkipFString();
                break;
            case UWhitezoneMissionCondition or USpawnVehicleItemDataAsset:
                Ar.Position += 8;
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
