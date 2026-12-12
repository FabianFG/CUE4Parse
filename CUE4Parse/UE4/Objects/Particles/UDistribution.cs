namespace CUE4Parse.UE4.Objects.Particles;

using CUE4Parse.UE4.Assets.Exports;

public abstract class UDistributionFloat : UObject;
public class UDistributionFloatConstant : UDistributionFloat;
public class UDistributionFloatUniform : UDistributionFloat;
public class UDistributionFloatParticleParameter : UDistributionFloatConstant;

public abstract class UDistributionVector : UObject;
public class UDistributionVectorConstant : UDistributionVector;
public class UDistributionVectorUniform : UDistributionVector;
public class UDistributionVectorParticleParameter : UDistributionVectorConstant;
public class UDistributionVectorConstantCurve : UDistributionVector;
