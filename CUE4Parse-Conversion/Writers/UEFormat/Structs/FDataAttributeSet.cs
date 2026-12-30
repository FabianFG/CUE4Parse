using System;
using System.Collections.Generic;
using CUE4Parse.UE4.Writers;

namespace CUE4Parse_Conversion.Writers.UEFormat.Structs;

public class FDataAttributeSet : ISerializable
{
    private readonly List<(string Name, Action<FArchiveWriter> Write)> _attributes = [];

    public void AddAttribute(string name, Action<FArchiveWriter> write)
    {
        _attributes.Add((name, write));
    }

    public void Serialize(FArchiveWriter Ar)
    {
        Ar.Write(_attributes.Count);
        foreach (var (name, write) in _attributes)
        {
            Ar.WriteFString(name);
            Ar.Write(0);
            var start = Ar.Position;
            write(Ar);
            Ar.WriteAt((int) (start - 4), (int) (Ar.Position - start));
        }
    }
}
