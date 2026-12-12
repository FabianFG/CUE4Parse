using CUE4Parse.UE4.Assets.Exports.MovieScene;

namespace CUE4Parse.UE4.Assets.Exports.UMG;

public abstract class UWidget : UObject;
public abstract class UTextWidget : UWidget;

public class UUserWidget : UWidget;
public class UButton : UWidget;
public class UCanvasPanel : UWidget;
public class UGridPanel : UWidget;
public class UHorizontalBox : UWidget;
public class UNamedSlot : UWidget;
public class UOverlay : UWidget;
public class USafeZone : UWidget;
public class UScaleBox : UWidget;
public class UScrollBox : UWidget;
public class USizeBox : UWidget;
public class USpacer : UWidget;
public class UUniformGridPanel : UWidget;
public class UVerticalBox : UWidget;
public class UBorder : UWidget;
public class UComboBoxString : UWidget;
public class UImage : UWidget;
public class USlider : UWidget;
public class UTileView : UWidget;
public class UTextBlock : UTextWidget;
public class UEditableText : UTextWidget;
public class UEditableTextBox : UTextWidget;
public class UMultiLineEditableTextBox : UTextWidget;
public class UCircularThrobber : UWidget;
public class UProgressBar : UWidget;
public class UWidgetSwitcher : UWidget;
public class URichTextBlock : UTextWidget;
public class UCanvasPanelSlot : UObject;
public class UScaleBoxSlot : UObject;
public class UBorderSlot : UObject;
public class UWidgetAnimation : UMovieSceneSequence;
