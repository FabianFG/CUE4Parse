using CUE4Parse.UE4.Assets.Exports.MovieScene;
using CUE4Parse.UE4.Assets.Exports.UMG;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Core.Misc;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public static class PUBGNewStateWidgets
{
    public static void Read(UWidget widget, FAssetArchive Ar)
    {
        Ar.Position += 4; // RenderOpacity
        if (widget is UTextWidget)
            _ = new FText(Ar); // Text

        if (widget is UMultiLineEditableTextBox)
            _ = new FText(Ar); // HintText

        if (widget is UUserWidget userWidget)
        {
            ReadUserWidget(userWidget, Ar);
            return;
        }

        Ar.Position += widget switch
        {
            UXtrmUITextBlock => 10,
            UEditableText => 37,
            UEditableTextBox => 53,
            UMultiLineEditableTextBox => 52,
            UXtrmUIOpenableWidgetSwitcher or UXtrmUIImage => 8,
            UTileView => 20,
            UBorder or UComboBoxString or UImage or USlider or UTextBlock => 4,
            _ => 0
        };
    }

    private static void ReadUserWidget(UUserWidget widget, FAssetArchive Ar)
    {
        Ar.Position += 4;
        Ar.Position += widget switch
        {
            UXtrmUICommonButtonImage => 66,
            UXtrmUICommonButton => 62,
            UXtrmUICommonButtonGroup => 20,
            UMapGridWidget => 116,
            UMiniMapWidget or UXtrmCheatButtonWidget or UXtrmCheatWidget or UXtrmOutGameCheatWidget => 16,
            UXtrmCheatGroupWidget or UXtrmCheatItemSlotWidget or UXtrmCheatTabSlotWidget
                or UXtrmRenderCheatButtonWidget or UXtrmRenderCheatWidget or UXtrmSoundCheatWidget
                or UXtrmTimeLimitAlarmWidget or UXtrmUISceneHeader or UBasicSettingWidget or USettingManualButton => 12,
            _ => 0
        };

        switch (widget)
        {
            case UXtrmTimeLimitAlarmWidget:
                _ = new FText(Ar); // NoticeText
                Ar.Position += sizeof(float);
                Ar.SkipFString();
                break;
            case USettingManualButton:
                Ar.SkipFString(); // Title localization key
                Ar.SkipFString(); // Description localization key
                Ar.Position += 12;
                break;
        }
    }

    public static void ReadAnimation(UMovieSceneSignedObject obj, FAssetArchive Ar)
    {
        obj.Signature = Ar.Read<FGuid>();
        switch (obj)
        {
            case UMovieSceneSection:
                Ar.Position += 36;
                break;
            case UMovieSceneTrack:
                Ar.Position += 20;
                if (obj is UMovieSceneColorTrack)
                    Ar.Position += 4;
                break;
            case UWidgetAnimation:
                Ar.Position += 3 * 4;
                Ar.SkipFString(); // DisplayLabel
                break;
        }
    }
}

public class UPoolScrollBox : UScrollBox;
public class UBasicSettingWidget : UUserWidget;
public class USettingManualButton : UUserWidget;
public class UMapGridWidget : UUserWidget;
public class UMiniMapWidget : UUserWidget;
public class UXtrmUIImage : UImage;
public class UXtrmUITextBlock : UTextBlock;
public class UXtrmUIOpenableWidgetSwitcher : UWidget;
public class UXtrmUICommonButton : UUserWidget;
public class UXtrmUICommonButtonImage : UXtrmUICommonButton;
public class UXtrmUICommonButtonGroup : UUserWidget;
public class UXtrmUICommonAlertNoti : UUserWidget;
public class UXtrmUISceneHeader : UUserWidget;
public class UXtrmCheatButtonWidget : UUserWidget;
public class UXtrmCheatGroupWidget : UUserWidget;
public class UXtrmCheatItemSlotWidget : UUserWidget;
public class UXtrmCheatTabSlotWidget : UUserWidget;
public class UXtrmCheatWidget : UUserWidget;
public class UXtrmOutGameCheatItem : UUserWidget;
public class UXtrmOutGameCheatWidget : UUserWidget;
public class UXtrmOutGameEventCheatWidget : UUserWidget;
public class UXtrmOutGameEventCheatListItem : UUserWidget;
public class UXtrmRenderCheatButtonWidget : UUserWidget;
public class UXtrmRenderCheatWidget : UUserWidget;
public class UXtrmSoundCheatWidget : UUserWidget;
public class UXtrmTimeLimitAlarmWidget : UUserWidget;
