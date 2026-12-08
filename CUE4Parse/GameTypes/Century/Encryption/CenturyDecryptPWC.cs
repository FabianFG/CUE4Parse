namespace CUE4Parse.GameTypes.Century.Encryption;

/// <summary>
/// Adapted from https://github.com/SexualReptilians/PWC2/blob/master/src/pwc2.c
/// reversed by Lyrthras, Nexrem
/// </summary>
public static class CenturyDecryptPWC
{
    private static readonly byte[] Seq =
    [
        0x53, 0x74, 0x62, 0x83, 0x72, 0x75, 0x61, 0xA3,
        0x24, 0x35, 0x33, 0x44, 0x43, 0x36, 0x32, 0x64,
        0x45, 0x58, 0x54, 0x67, 0x64, 0x59, 0x53, 0x87,
    ];

    public static void CenturyDecrypt(byte[] input)
    {
        ArgumentNullException.ThrowIfNull(input);

        byte[] seq = Seq;
        byte x = 0;
        int off = input.Length;
        for (int m = 0; m < 10; m++)
        {
            for (int n = 0; n < 24; n++)
            {
                byte s = seq[n];
            
                off -= s >> 4;
                if (off < 0) return;
                x ^= input[off];
            
                off -= s & 0x0F;
                if (off < 0) return;
                input[off] ^= x;
            }
        }
    }
}
