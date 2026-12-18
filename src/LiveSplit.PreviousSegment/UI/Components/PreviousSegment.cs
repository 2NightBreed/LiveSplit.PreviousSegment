using LiveSplit.Localization;
using LiveSplit.Model;
using LiveSplit.Model.Comparisons;
using LiveSplit.TimeFormatters;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace LiveSplit.UI.Components;

[GlobalFontConsumer(GlobalFont.TimesFont | GlobalFont.TextFont)]
public class PreviousSegment : IComponent
{
    private static string T(string source) => UiLocalizer.Translate(source, LanguageResolver.ResolveCurrentCultureLanguage());

    protected InfoTimeComponent InternalComponent { get; set; }
    public PreviousSegmentSettings Settings { get; set; }

    protected DeltaTimeFormatter DeltaFormatter { get; set; }
    protected PossibleTimeSaveFormatter TimeSaveFormatter { get; set; }
    protected RegularTimeFormatter SegmentTimeFormatter { get; set; }

    public float PaddingTop => InternalComponent.PaddingTop;
    public float PaddingLeft => InternalComponent.PaddingLeft;
    public float PaddingBottom => InternalComponent.PaddingBottom;
    public float PaddingRight => InternalComponent.PaddingRight;

    private string previousNameText { get; set; }

    public IDictionary<string, Action> ContextMenuControls => null;

    public PreviousSegment(LiveSplitState state)
    {
        DeltaFormatter = new DeltaTimeFormatter()
        {
            UseCustomDeltaTimeFormatter = true
        };
        TimeSaveFormatter = new PossibleTimeSaveFormatter()
        {
            UseCustomDeltaTimeFormatter = true
        };
        SegmentTimeFormatter = new RegularTimeFormatter();
        Settings = new PreviousSegmentSettings()
        {
            CurrentState = state
        };
        InternalComponent = new InfoTimeComponent(null, null, DeltaFormatter);
        state.ComparisonRenamed += state_ComparisonRenamed;
    }

    private void state_ComparisonRenamed(object sender, EventArgs e)
    {
        var args = (RenameEventArgs)e;
        if (Settings.Comparison == args.OldName)
        {
            Settings.Comparison = args.NewName;
            ((LiveSplitState)sender).Layout.HasChanged = true;
        }
    }

    private void PrepareDraw(LiveSplitState state)
    {
        InternalComponent.DisplayTwoRows = Settings.Display2Rows;
        InternalComponent.NameLabel.HasShadow
            = InternalComponent.ValueLabel.HasShadow
            = state.LayoutSettings.DropShadows;
        InternalComponent.NameLabel.ForeColor = Settings.OverrideTextColor ? Settings.TextColor : state.LayoutSettings.TextColor;
    }

    private void DrawBackground(Graphics g, LiveSplitState state, float width, float height)
    {
        if (Settings.BackgroundColor.A > 0
            || (Settings.BackgroundGradient != GradientType.Plain
            && Settings.BackgroundColor2.A > 0))
        {
            var gradientBrush = new LinearGradientBrush(
                new PointF(0, 0),
                Settings.BackgroundGradient == GradientType.Horizontal ? new PointF(width, 0) : new PointF(0, height),
                Settings.BackgroundColor,
                Settings.BackgroundGradient == GradientType.Plain ? Settings.BackgroundColor : Settings.BackgroundColor2);
            g.FillRectangle(gradientBrush, 0, 0, width, height);
        }
    }

    public void DrawVertical(Graphics g, LiveSplitState state, float width, Region clipRegion)
    {
        DrawBackground(g, state, width, VerticalHeight);
        PrepareDraw(state);
        InternalComponent.DrawVertical(g, state, width, clipRegion);
    }

    public void DrawHorizontal(Graphics g, LiveSplitState state, float height, Region clipRegion)
    {
        DrawBackground(g, state, HorizontalWidth, height);
        PrepareDraw(state);
        InternalComponent.DrawHorizontal(g, state, height, clipRegion);
    }

    public float VerticalHeight => InternalComponent.VerticalHeight;

    public float MinimumWidth => InternalComponent.MinimumWidth;

    public float HorizontalWidth => InternalComponent.HorizontalWidth;

    public float MinimumHeight => InternalComponent.MinimumHeight;

    public string ComponentName
        => T("Previous Segment") + (Settings.Comparison == "Current Comparison"
            ? ""
            : " (" + CompositeComparisons.GetShortComparisonName(Settings.Comparison) + ")");

    public Control GetSettingsControl(LayoutMode mode)
    {
        Settings.Mode = mode;
        return Settings;
    }

    public void SetSettings(System.Xml.XmlNode settings)
    {
        Settings.SetSettings(settings);
    }

    public System.Xml.XmlNode GetSettings(System.Xml.XmlDocument document)
    {
        return Settings.GetSettings(document);
    }

    public TimeSpan? GetPossibleTimeSave(LiveSplitState state, int splitIndex, string comparison)
    {
        TimeSpan prevTime = TimeSpan.Zero;
        TimeSpan? bestSegments = state.Run[splitIndex].BestSegmentTime[state.CurrentTimingMethod];

        while (splitIndex > 0 && bestSegments != null)
        {
            TimeSpan? splitTime = state.Run[splitIndex - 1].Comparisons[comparison][state.CurrentTimingMethod];
            if (splitTime != null)
            {
                prevTime = splitTime.Value;
                break;
            }
            else
            {
                splitIndex--;
                bestSegments += state.Run[splitIndex].BestSegmentTime[state.CurrentTimingMethod];
            }
        }

        TimeSpan? time = state.Run[splitIndex].Comparisons[comparison][state.CurrentTimingMethod] - prevTime - bestSegments;

        if (time < TimeSpan.Zero)
        {
            time = TimeSpan.Zero;
        }

        return time;
    }

    public void Update(IInvalidator invalidator, LiveSplitState state, float width, float height, LayoutMode mode)
    {
        string comparison = Settings.Comparison == "Current Comparison" ? state.CurrentComparison : Settings.Comparison;
        if (!state.Run.Comparisons.Contains(comparison))
        {
            comparison = state.CurrentComparison;
        }

        string comparisonName = CompositeComparisons.GetShortComparisonName(comparison);
        string componentName = T("Previous Segment") + (Settings.Comparison == "Current Comparison" ? "" : " (" + comparisonName + ")");
        string comparisonSuffix = Settings.Comparison == "Current Comparison" ? "" : " (" + comparisonName + ")";
        string possibleTimeSaveName = T("Possible Time Save") + comparisonSuffix;

        InternalComponent.LongestString = componentName;

        DeltaFormatter.Accuracy = Settings.DeltaAccuracy;
        DeltaFormatter.DropDecimals = Settings.DropDecimals;
        TimeSaveFormatter.Accuracy = Settings.TimeSaveAccuracy;
        TimeSaveFormatter.DropDecimals = Settings.DropDecimalsPossibleTimeSave;
        SegmentTimeFormatter.Accuracy = Settings.SegmentTimeAccuracy;

        TimeSpan? timeChange = null;
        TimeSpan? timeSave = null;
        TimeSpan? segmentTime = null;
        TimeSpan? liveSegment = LiveSplitStateHelper.CheckLiveDelta(state, false, comparison, state.CurrentTimingMethod);
        Color textColor = Settings.OverrideTextColor ? Settings.TextColor : state.LayoutSettings.TextColor;
        bool isFirstSegment = state.CurrentSplitIndex == 0;
        bool showPossibleTimeSaveText = Settings.ShowPossibleTimeSaveText;
        bool isNotRunning = state.CurrentPhase == TimerPhase.NotRunning;
        bool showPossibleTimeSaveTextAndEnabled = showPossibleTimeSaveText
            && Settings.ShowPossibleTimeSave
            && !Settings.ShowSegmentTime;
        bool displayPossibleTimeSaveName = showPossibleTimeSaveTextAndEnabled
            && !isNotRunning
            && isFirstSegment
            && liveSegment == null;
        bool displayCombinedName = showPossibleTimeSaveTextAndEnabled
            && !isNotRunning
            && (liveSegment != null || !isFirstSegment);
        string combinedName = liveSegment != null
            ? T("Live Segment") + "/ " + T("Possible Time Save") + comparisonSuffix
            : T("Previous Segment") + "/ " + T("Possible Time Save") + comparisonSuffix;

        if (displayPossibleTimeSaveName)
        {
            timeSave = GetPossibleTimeSave(state, 0, comparison);
            InternalComponent.InformationName = possibleTimeSaveName;
            InternalComponent.LongestString = possibleTimeSaveName;
            InternalComponent.ValueLabel.ForeColor = textColor;
        }
        else if (state.CurrentPhase != TimerPhase.NotRunning)
        {
            if (liveSegment != null)
            {
                timeChange = liveSegment;
                segmentTime = LiveSplitStateHelper.GetLiveSegmentTime(state, state.CurrentSplitIndex, state.CurrentTimingMethod);
                timeSave = GetPossibleTimeSave(state, state.CurrentSplitIndex, comparison);
                InternalComponent.InformationName = displayCombinedName
                    ? combinedName
                    : T("Live Segment") + comparisonSuffix;
            }
            else if (state.CurrentSplitIndex > 0)
            {
                timeChange = LiveSplitStateHelper.GetPreviousSegmentDelta(state, state.CurrentSplitIndex - 1, comparison, state.CurrentTimingMethod);
                segmentTime = LiveSplitStateHelper.GetPreviousSegmentTime(state, state.CurrentSplitIndex - 1, state.CurrentTimingMethod);
                timeSave = GetPossibleTimeSave(state, state.CurrentSplitIndex - 1, comparison);
                InternalComponent.InformationName = displayCombinedName ? combinedName : componentName;
            }
            else
            {
                InternalComponent.InformationName = displayCombinedName ? combinedName : componentName;
            }

            if (timeChange != null)
            {
                InternalComponent.ValueLabel.ForeColor = liveSegment != null
                    ? LiveSplitStateHelper.GetSplitColor(state, timeChange, state.CurrentSplitIndex, false, false, comparison, state.CurrentTimingMethod).Value
                    : LiveSplitStateHelper.GetSplitColor(state, timeChange.Value, state.CurrentSplitIndex - 1, false, true, comparison, state.CurrentTimingMethod).Value;
            }
            else
            {
                Color? color = LiveSplitStateHelper.GetSplitColor(state, null, state.CurrentSplitIndex - 1, true, true, comparison, state.CurrentTimingMethod)
                    ?? (Settings.OverrideTextColor ? Settings.TextColor : state.LayoutSettings.TextColor);
                InternalComponent.ValueLabel.ForeColor = color.Value;
            }
        }
        else
        {
            if (displayCombinedName)
            {
                timeSave = GetPossibleTimeSave(state, 0, comparison);
            }

            InternalComponent.InformationName = displayCombinedName ? combinedName : componentName;
            InternalComponent.ValueLabel.ForeColor = Settings.OverrideTextColor ? Settings.TextColor : state.LayoutSettings.TextColor;
        }

        bool hasPossibleTimeSave = timeSave.HasValue && timeSave.Value != TimeSpan.Zero;
        displayPossibleTimeSaveName = displayPossibleTimeSaveName && hasPossibleTimeSave;
        displayCombinedName = displayCombinedName && hasPossibleTimeSave;

        if (!displayPossibleTimeSaveName && !displayCombinedName)
        {
            InternalComponent.InformationName = liveSegment != null
                ? T("Live Segment") + comparisonSuffix
                : componentName;
            InternalComponent.LongestString = componentName;
        }

        if (displayCombinedName)
        {
            InternalComponent.LongestString = combinedName;
        }

        string segmentTimeHelperText = Settings.ShowSegmentTime && Settings.ShowSegmentTimeHelperText
            ? " " + T("Delta") + " / " + T("Time")
            : "";
        InternalComponent.InformationName += segmentTimeHelperText;
        InternalComponent.LongestString += segmentTimeHelperText;

        if (InternalComponent.InformationName != previousNameText)
        {
            InternalComponent.AlternateNameText.Clear();
            if (displayPossibleTimeSaveName)
            {
                InternalComponent.AlternateNameText.Add(T("Possible Time Save"));
                InternalComponent.AlternateNameText.Add(T("Poss. Time Save"));
                InternalComponent.AlternateNameText.Add(T("Time Save"));
            }
            else if (displayCombinedName)
            {
                string combinedBaseName = liveSegment != null ? T("Live Segment") : T("Previous Segment");
                string combinedShortName = liveSegment != null ? T("Live Seg.") : T("Prev. Segment");
                string combinedShorterName = liveSegment != null ? T("Live Seg.") : T("Prev. Seg.");
                string combinedShortestName = liveSegment != null ? T("Live Seg.") : T("Prev. Seg.");
                InternalComponent.AlternateNameText.Add(combinedBaseName + "/ " + T("Possible Time Save"));
                InternalComponent.AlternateNameText.Add(combinedShortName + "/ " + T("Poss. Time Save"));
                InternalComponent.AlternateNameText.Add(combinedShorterName + "/ " + T("Poss. Time Save"));
                InternalComponent.AlternateNameText.Add(combinedShortestName + "/ " + T("Poss. Time Save"));
                InternalComponent.AlternateNameText.Add(combinedShortestName + "/ " + T("Poss. Time Save"));
                InternalComponent.AlternateNameText.Add(combinedShortestName + "/ " + T("Time Save"));
            }
            else if (liveSegment != null)
            {
                InternalComponent.AlternateNameText.Add(T("Live Segment"));
                InternalComponent.AlternateNameText.Add(T("Live Seg."));
            }
            else
            {
                InternalComponent.AlternateNameText.Add(T("Previous Segment"));
                InternalComponent.AlternateNameText.Add(T("Prev. Segment"));
                InternalComponent.AlternateNameText.Add(T("Prev. Seg."));
            }

            if (segmentTimeHelperText.Length > 0)
            {
                foreach (string alternate in InternalComponent.AlternateNameText.ToArray())
                {
                    InternalComponent.AlternateNameText.Add(alternate + segmentTimeHelperText);
                }
            }

            previousNameText = InternalComponent.InformationName;
        }

        InternalComponent.NameLabel.TextSegments = displayPossibleTimeSaveName
            ? new[]
            {
                new SimpleLabel.TextSegment(T("Possible Time Save"), state.LayoutSettings.AheadGainingTimeColor),
                new SimpleLabel.TextSegment(T("Poss. Time Save"), state.LayoutSettings.AheadGainingTimeColor),
                new SimpleLabel.TextSegment(T("Time Save"), state.LayoutSettings.AheadGainingTimeColor)
            }
            : displayCombinedName
                ? new[]
                {
                    new SimpleLabel.TextSegment(liveSegment != null ? T("Live Segment") : T("Previous Segment"), textColor),
                    new SimpleLabel.TextSegment(liveSegment != null ? T("Live Seg.") : T("Prev. Segment"), textColor),
                    new SimpleLabel.TextSegment(liveSegment != null ? T("Live Seg.") : T("Prev. Seg."), textColor),
                    new SimpleLabel.TextSegment("/ ", textColor),
                    new SimpleLabel.TextSegment(T("Possible Time Save"), state.LayoutSettings.AheadGainingTimeColor),
                    new SimpleLabel.TextSegment(T("Poss. Time Save"), state.LayoutSettings.AheadGainingTimeColor),
                    new SimpleLabel.TextSegment(T("Time Save"), state.LayoutSettings.AheadGainingTimeColor)
                }
                : null;

        bool shouldShowPossibleTimeSave = hasPossibleTimeSave && Settings.ShowPossibleTimeSave && !Settings.ShowSegmentTime;

        string deltaText = displayPossibleTimeSaveName ? "" : DeltaFormatter.Format(timeChange);
        string timeSaveText = shouldShowPossibleTimeSave ? TimeSaveFormatter.Format(timeSave) : null;
        string segmentTimeText = Settings.ShowSegmentTime && segmentTime.HasValue ? SegmentTimeFormatter.Format(segmentTime) : null;
        string secondaryText = segmentTimeText ?? timeSaveText;
        InternalComponent.InformationValue = displayPossibleTimeSaveName
            ? timeSaveText ?? ""
            : deltaText + (secondaryText != null ? " / " + secondaryText : "");

        Color deltaColor = InternalComponent.ValueLabel.ForeColor;
        InternalComponent.ValueLabel.TextSegments = displayPossibleTimeSaveName
            ? timeSaveText != null
                ? new[]
                {
                    new SimpleLabel.TextSegment(timeSaveText, state.LayoutSettings.AheadGainingTimeColor)
                }
                : Array.Empty<SimpleLabel.TextSegment>()
            : secondaryText != null
                ? new[]
                {
                    new SimpleLabel.TextSegment(deltaText, deltaColor),
                    new SimpleLabel.TextSegment(" / ", textColor),
                    new SimpleLabel.TextSegment(secondaryText, segmentTimeText != null ? textColor : state.LayoutSettings.AheadGainingTimeColor)
                }
                : new[]
                {
                    new SimpleLabel.TextSegment(deltaText, deltaColor)
                };

        InternalComponent.Update(invalidator, state, width, height, mode);
    }

    public void Dispose()
    {
    }

    public int GetSettingsHashCode()
    {
        return Settings.GetSettingsHashCode();
    }
}
