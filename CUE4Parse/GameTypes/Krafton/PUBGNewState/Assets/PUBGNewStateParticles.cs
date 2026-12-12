using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Particles;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public static class PUBGNewStateParticles
{
    public static void SerializeModule(UParticleModule module, FAssetArchive Ar)
    {
        Ar.Position += 1; // LODValidity
        Ar.Position += module switch
        {
            UParticleModuleRequired => 123,
            UParticleModuleTypeDataRibbon => 33,
            UParticleModuleTypeDataBeam2 => 30,
            UParticleModuleLocationBoneSocket => 22,
            UParticleModuleLight => 20,
            UParticleModuleSizeScaleBySpeed => 16,
            UParticleModuleCollision => 13,
            UParticleModuleAccelerationConstant or UParticleModuleSpawnPerUnit
                or UParticleModuleVelocityCone => 12,
            UParticleModuleLocationEmitter => 9,
            UParticleModuleLocation or UParticleModulePivotOffset
                or UParticleModuleTypeDataMesh => 8,
            UParticleModuleBeamTarget or UParticleModuleTrailSource => 6,
            UParticleModuleAttractorParticle => 5,
            UParticleModuleParameterDynamic or UParticleModuleSubUVMovie => 4,
            UParticleModuleBeamSource => 2,
            UParticleModuleCameraOffset or UParticleModuleEventReceiverSpawn
                or UParticleModuleLocationPrimitiveCylinder or UParticleModuleLocationStaticVertSurface
                or UParticleModuleOrbit or UParticleModuleOrientationAxisLock
                or UParticleModuleSpawn => 1,
            _ => 0
        };
    }
}
