using CUE4Parse_Conversion.Textures.ASTC;
using CUE4Parse_Conversion.Textures.BC;

namespace CUE4Parse.Tests.Textures;

public class ASTCDecoderTests
{
    [Fact]
    public void NormalRGRestoresGreenFromAlpha()
    {
        // Constant color block with X in RGB and Y in alpha.
        const byte x = 96, y = 160;
        byte[] block = [0xFC, 0xFD, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, x, x, x, x, x, x, y, y];
        var pixels = ASTCDecoder.DecodeASTC(block, 4, 4, 1, 4, 4, ASTCDecoder.AstcChannelMode.RRRG);
        byte[] expected = [x, y, BCDecoder.GetZNormal(x, y), 255];
        for (var offset = 0; offset < pixels.Length; offset += 4)
            Assert.Equal(expected, pixels[offset..(offset + 4)]);
    }
}
