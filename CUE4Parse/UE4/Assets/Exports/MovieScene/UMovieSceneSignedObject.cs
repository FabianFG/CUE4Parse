using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.Misc;

namespace CUE4Parse.UE4.Assets.Exports.MovieScene;

public class UMovieSceneSignedObject : UObject
{
    public FGuid Signature;

    public override void Deserialize(FAssetArchive Ar, long validPos)
    {
        base.Deserialize(Ar, validPos);

        Signature = GetOrDefault(nameof(Signature), Signature);
    }
}

public class UMovieScene : UMovieSceneSignedObject;

public abstract class UMovieSceneSection : UMovieSceneSignedObject;
public class UMovieScene2DTransformSection : UMovieSceneSection;
public class UMovieSceneBoolSection : UMovieSceneSection;
public class UMovieSceneVectorSection : UMovieSceneSection;
public class UMovieSceneEventTriggerSection : UMovieSceneSection;
public class UMovieSceneByteSection : UMovieSceneSection;
public class UMovieSceneColorSection : UMovieSceneSection;
public class UMovieSceneMarginSection : UMovieSceneSection;
public class UMovieSceneFloatSection : UMovieSceneSection;
public class UMovieSceneParameterSection : UMovieSceneSection;

public abstract class UMovieSceneTrack : UMovieSceneSignedObject;
public class UMovieScene2DTransformTrack : UMovieSceneTrack;
public class UMovieSceneBoolTrack : UMovieSceneTrack;
public class UMovieSceneVectorTrack : UMovieSceneTrack;
public class UMovieSceneByteTrack : UMovieSceneTrack;
public class UMovieSceneColorTrack : UMovieSceneTrack;
public class UMovieSceneMarginTrack : UMovieSceneTrack;
public class UMovieSceneEventTrack : UMovieSceneTrack;
public class UMovieSceneFloatTrack : UMovieSceneTrack;
public class UMovieSceneWidgetMaterialTrack : UMovieSceneTrack;
