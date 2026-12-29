using CUE4Parse.UE4.Assets.Exports.Material;
using CUE4Parse.UE4.Readers;

namespace CUE4Parse.UE4.Assets.Exports.Niagara.NiagaraShader;

public class FNiagaraShaderMapContent : FShaderMapContent
{
    public string? FriendlyName;
    public string? DebugDescription;
    public FNiagaraShaderMapId ShaderMapId = null!;

    public override void Deserialize(FMemoryImageArchive Ar)
    {
        base.Deserialize(Ar);

        if (Ar.Game < GAME_UE5_4)
        {
            FriendlyName = Ar.ReadFString();
            DebugDescription = Ar.ReadFString();
            // empty struct NiagaraCompilationOutput = new FNiagaraComputeShaderCompilationOutput(Ar);
        }

        ShaderMapId = new FNiagaraShaderMapId(Ar);
    }
}
