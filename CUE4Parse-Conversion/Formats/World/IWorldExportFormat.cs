using CUE4Parse_Conversion.Dto.World;

namespace CUE4Parse_Conversion.Formats.World;

public interface IWorldExportFormat : IExportFormat
{
    public ExportFile Build(SceneDto dto, WorldAssetPaths paths);
}
