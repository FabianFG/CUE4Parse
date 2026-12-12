using CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.MovieScene;
using CUE4Parse.UE4.Assets.Exports.UMG;
using CUE4Parse.UE4.Assets.Readers;
using CUE4Parse.UE4.Objects.Core.i18N;
using CUE4Parse.UE4.Objects.Core.Misc;

namespace CUE4Parse.GameTypes.Krafton.PUBGNewState.Assets;

public static class PUBGNewStateWidgets
{
    public static void Serialize(UWidget widget, FAssetArchive Ar)
    {
        Ar.Position += 4; // RenderOpacity
        if (widget is UTextWidget)
            _ = new FText(Ar); // Text

        if (widget is UMultiLineEditableTextBox)
            _ = new FText(Ar); // HintText

        if (widget is UUserWidget userWidget)
        {
            SerializeUserWidget(userWidget, Ar);
            return;
        }

        Ar.Position += widget switch
        {
            UXtrmUITextBlock => 10,
            UEditableText => 37,
            UEditableTextBox => 53,
            UMultiLineEditableTextBox => 52,
            UXtrmUIOpenableWidgetSwitcher or UXtrmUIImage or UPoolWrapBox or UCustomListView => 8,
            UTileView => 20,
            UBorder or UComboBoxString or UImage or USlider or UTextBlock or URichTextBlock => 4,
            _ => 0
        };
    }

    private static void SerializeUserWidget(UUserWidget widget, FAssetArchive Ar)
    {
        Ar.Position += 4;
        Ar.Position += widget switch
        {
            UXtrmUICommonNumericStepper or UXtrmUIEventBingoPanel
                or UXtrmUIEventNierCollaborationItem or UXtrmUIEvtActContentsEvtSeqItem
                or UXtrmUIEvtRouletteRollWidget or UXtrmUIHalloween2022MsnProgress => 4,
            UXtrmUIEventFriendMissionGauge or UXtrmUIEventValentineMissionGauge => 8,
            UXtrmKillfeedSkinBaseWidget or UXtrmUIEvent2023FriendInvite
                or UXtrmUIEvent2023FriendInvitedUser or UXtrmUIEventAccumulateUse
                or UXtrmUIEventAllStarRltExchange or UXtrmUIEventFriendMission
                or UXtrmUIEventHiker or UXtrmUIEventInviteFriends
                or UXtrmUIEventLoginContinueTime or UXtrmUIEventMissionAchievement
                or UXtrmUIEventNierCollaboration or UXtrmUIEventRoulette
                or UXtrmUIEventValentine2023 or UXtrmUIEventVehicleMaster
                or UXtrmUIEventWeekendAttend or UXtrmUIEventWeeklyMission
                or UXtrmUIEventWeeklyRefreshMission or UXtrmUILobbyStorePageSpin
                or UXtrmUIPopupAllStarRouletteInfo or UXtrmUIPopupEventExchange
                or UXtrmUIPopupMarbleReward or UXtrmUIValentine2023LBHomeInterAC => 12,
            UXtrmUIEventMarblePanel or UXtrmUIEventReturnUser => 16,
            UDiceNumberMessageWidget or UXtrmUIEventBingo
                or UXtrmUIEventExchange or UXtrmUIEventHalloween2022 => 20,
            UXtrmUIEventDailyRoulette => 12,
            UXtrmUICommonProgressBarImaged => 25,
            UXtrmUICommonProfileIcon => 28,
            UXtrmUIEventCommonAttendance => 12,
            UXtrmUIEventPurchase => 12,
            UXtrmUIEventMarble => 12,
            UXtrmUIEvtRouletteDailyItem => 70,
            UXtrmUICommonItem or UXtrmUICommonItemMat
                or UXtrmUILobbySpinCoinStoreItem or UXtrmUILobbySpinStoreItem => 110,
            UXtrmUIEvtRouletteRollSlot => 118,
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
            case UXtrmUIEventMarble:
                Ar.SkipFString();
                Ar.SkipFString();
                break;
            case UXtrmUIEventCommonAttendance or UXtrmUIEventPurchase:
                Ar.SkipFString();
                break;
            case UXtrmUICommonEditableTextBox:
                _ = new FText(Ar);
                Ar.Position += 1;
                break;
            case UXtrmUIEventDailyRoulette:
                _ = new FText(Ar);
                break;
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

    public static void SerializeAnimation(UMovieSceneSignedObject obj, FAssetArchive Ar)
    {
        obj.Signature = Ar.Read<FGuid>();
        switch (obj)
        {
            case UMovieSceneVectorSection:
                Ar.Position += 40;
                break;
            case UMovieSceneSection:
                Ar.Position += 36;
                break;
            case UMovieSceneTrack:
                Ar.Position += 20;
                if (obj is UMovieSceneColorTrack or UMovieSceneVectorTrack)
                    Ar.Position += 4;
                break;
            case UWidgetAnimation:
                Ar.Position += 3 * 4;
                Ar.SkipFString(); // DisplayLabel
                break;
        }
    }
}

public class UCanvasPanelSlotData : UObject;
public class UScaleBoxSlotData : UObject;
public class UUIParticle : UWidget;
public class UUIParticleEmitter : UWidget;
public class UPoolScrollBox : UScrollBox;
public class UBasicSettingWidget : UUserWidget;
public class USettingManualButton : UUserWidget;
public class UMapGridWidget : UUserWidget;
public class UMiniMapWidget : UUserWidget;
public class UXtrmUIDownloadImage : UXtrmUIImage;
public class UPoolWrapBox : UWidget;
public class UCustomListView : UWidget;
public class UXtrmUIEditableText : UEditableText;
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
