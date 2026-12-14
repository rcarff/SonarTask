using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SonarTask.Core;
using SonarTask.Rendering;
using SonarTask.Services;
using UnityEngine;
using UnityEngine.UI;

namespace SonarTask.UI {
public sealed class SonarTaskScreen : SonarScreen {
    ExperimentRuntime rt;
    ResultRecorder recorder;
    AudioService audioService;
    ResolvedPhase phase;
    Button instructionsButton; GameObject confidenceHighlight; bool instructionsOpen, recordingReady;
    // AutoStart countdown (wall-clock UI timer; never part of the deterministic simulation clock).
    float countdownLeft = -1; bool exitModalOpen; InstructionsOverlay openOverlay; RectTransform countdownBanner; Text countdownText;
    Button startPause, exit, confirm, clearSelectionButton;
    Text phaseText, elapsedText, remainingText, feedbackText, tallyText, alertText, trainingInfo;
    GameObject feedbackCorrectIcon, feedbackPartialIcon, feedbackIncorrectIcon;
    Transform left, right, rightContent, classGrid, confidenceRow;
    PopupDropdown trainingDrop;
    readonly List<Button> classButtons = new();
    readonly List<Toggle> confidence = new();
    readonly List<SignalDefinition> trainingSignals = new();
    readonly List<WaterfallDisplay> lofars = new();
    WaterfallDisplay bth;
    bool hasSelection;
    bool awaitingConfidence;
    bool endPopupShown;
    string completionCode = "";
    float selectionBearing;
    List<ResolvedSignal> selectedSignals = new();
    string selectedClass;
    string trainingClassification;
    ClassCorrectness selectedCorrect;
    // Overall totals for the run, and the tally shown in the feedback section (reset per ResetScoreWhenPhaseStarts).
    int correct, incorrect, partial, signalsStartedTotal;
    int shownCorrect, shownIncorrect, shownPartial, phaseSignals, configuredPhaseIndex = -1;
    readonly List<PhaseScore> phaseScores = new();
    readonly List<ActiveAlertLine> alerts = new();
    float scanAccumulator;
    string definitionJson;
    Text lslStatus;
    Image lslShape;

    sealed class ActiveAlertLine { public ResolvedAlert alert; public float expires; }
    sealed class PhaseScore { public string name; public int correct, partial, incorrect, signals; }

    public override void Build(ScreenManager m) {
        base.Build(m);
        if (AppState.ResolvedExperiment == null || AppState.LoadedDefinition == null) {
            Modal.Show(Manager.Root, "No experiment", "No experiment is loaded.", () => m.Selection());
            return;
        }

        rt = new ExperimentRuntime(AppState.ResolvedExperiment);
        var runGo = new GameObject("RunRecorder:" + Guid.NewGuid().ToString("N").Substring(0, 8));
        UnityEngine.Object.DontDestroyOnLoad(runGo);
        recorder = runGo.AddComponent<ResultRecorder>();
        audioService = gameObject.AddComponent<AudioService>();
        audioService.Init();
        definitionJson = string.IsNullOrWhiteSpace(AppState.LoadedDefinitionJson)
            ? JsonConvert.SerializeObject(AppState.LoadedDefinition, Formatting.None)
            : AppState.LoadedDefinitionJson;

        try {
            BuildShell();
            HookRuntime();
            ConfigurePhase();
        }
        catch (Exception e) {
            Debug.LogException(e);
            enabled = false;
            if (recorder) Destroy(recorder.gameObject);
            Modal.Show(Manager.Root, "Sonar Task initialization failed",
                e.Message + "\n\nCheck the browser developer console for the full exception.",
                () => Manager.Selection());
            return;
        }

        startPause.interactable = false;
        recorder.Begin(AppState.SelectedPackage, AppState.LoadedDefinition, definitionJson, (ok, e) => {
            recordingReady = ok; RefreshPhaseControls();
            startPause.interactable = ok;
            if(ok) BeginAutoStartCountdown();
            if(ok && phase.AutoShowInstructions) ShowInstructions(true);
            if (!ok) Modal.Show(Manager.Root, "Result storage unavailable", e, () => Manager.Selection());
        });
    }

    void BuildShell() {
        var top = transform.Find("TopBar");
        startPause = top.Find("StartPauseButton").GetComponent<Button>();
        instructionsButton = top.Find("InstructionsButton")?.GetComponent<Button>() ?? UIFactory.Button("Instructions",top,null);
        instructionsButton.name="InstructionsButton"; UIFactory.Size(instructionsButton,54,155); int startIndex=startPause.transform.GetSiblingIndex();if(instructionsButton.transform.GetSiblingIndex()<startIndex)startIndex--;instructionsButton.transform.SetSiblingIndex(startIndex);
        instructionsButton.onClick.RemoveAllListeners(); instructionsButton.onClick.AddListener(()=>ShowInstructions(false));
        phaseText = top.Find("PhaseText").GetComponent<Text>();
        elapsedText = top.Find("ExperimentTimer/ElapsedText").GetComponent<Text>();
        remainingText = top.Find("ExperimentTimer/RemainingText").GetComponent<Text>();
        var info = top.Find("InfoText").GetComponent<Text>();
        exit = top.Find("ExitButton").GetComponent<Button>();
        left = transform.Find("Left");
        right = transform.Find("Right");
        rightContent = right.Find("RightContent");

        startPause.onClick.RemoveAllListeners();
        startPause.onClick.AddListener(StartPause);
        exit.onClick.RemoveAllListeners();
        exit.onClick.AddListener(Exit);
        info.text = $"Subject: {AppState.SubjectId}    Experiment: {AppState.LoadedDefinition.RunName}";
        if (!AppState.ResolvedExperiment.LslEnabled) return;
        var chip = UIFactory.GO("LslStatus", top);
        UIFactory.Size((RectTransform)chip.transform, 54, 175);
        chip.transform.SetSiblingIndex(exit.transform.GetSiblingIndex());
        var layout = chip.AddComponent<HorizontalLayoutGroup>();
        layout.childControlWidth = true; layout.childControlHeight = true;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.MiddleCenter; layout.spacing = 6;
        var shape = UIFactory.GO("ConnectionShape", chip.transform);
        lslShape = shape.AddComponent<Image>();
        var size = shape.AddComponent<LayoutElement>(); size.preferredWidth = 10; size.preferredHeight = 10;
        lslStatus = UIFactory.Text(LslService.Ensure().Status, chip.transform, 12, TextAnchor.MiddleLeft);
    }

    void BuildDisplays() {
        ClearChildren(left);
        lofars.Clear();
        float bthH = .43f;
        int n = phase.LOFARViews.Count;
        if (n == 0) throw new InvalidOperationException($"Phase '{phase.Name}' has no LOFARViews after resolution.");

        // One shared LOFAR heading sits above the entire dynamic LOFAR stack. Individual
        // views show only their axes/ranges so frequency labels never collide with titles.
        var lofarHeader = UIFactory.Text("LOFAR", left, 16, TextAnchor.UpperCenter);
        var headerRect = lofarHeader.rectTransform;
        headerRect.anchorMin = new Vector2(0, 1);
        headerRect.anchorMax = new Vector2(1, 1);
        headerRect.pivot = new Vector2(.5f, 1);
        headerRect.sizeDelta = new Vector2(0, 24);
        headerRect.anchoredPosition = new Vector2(0, -2);

        float lofarTop = .955f;
        float lofarTotal = lofarTop - bthH - .012f;
        for (int i = 0; i < n; i++) {
            float y1 = bthH + .012f + lofarTotal * (n - i - 1) / n;
            float y2 = bthH + .012f + lofarTotal * (n - i) / n;
            var r = UIFactory.Rect("LOFAR " + (i + 1), left, new Vector2(0, y1), new Vector2(1, y2), new Vector2(4, 3), new Vector2(-4, -3));
            var w = r.gameObject.AddComponent<WaterfallDisplay>();
            w.Build(WaterfallAxis.Frequency, phase.LOFARViews[i], "", phase.WaterfallScanRateHz);
            lofars.Add(w);
        }
        var br = UIFactory.Rect("BTH", left, new Vector2(0, 0), new Vector2(1, bthH), new Vector2(4, 2), new Vector2(-4, -3));
        bth = br.gameObject.AddComponent<WaterfallDisplay>();
        bth.Build(WaterfallAxis.Bearing, phase.BTHView, "BTH — Bearing / Time History", phase.WaterfallScanRateHz);
        bth.BearingClicked += OnBthClick;

        // This is intentionally outside the Plot rectangle so it sits below the graph,
        // in the lower-right annotation/control band of the BTH display.
        clearSelectionButton = UIFactory.Button("Clear Selection", br, () => ClearSelection(), 13);
        var clearRect = clearSelectionButton.GetComponent<RectTransform>();
        clearRect.anchorMin = new Vector2(1, 0);
        clearRect.anchorMax = new Vector2(1, 0);
        clearRect.pivot = new Vector2(1, 0);
        clearRect.sizeDelta = new Vector2(132, 28);
        clearRect.anchoredPosition = new Vector2(-8, 4);
        clearSelectionButton.interactable = false;
    }

    void BuildRight() {
        var train = rightContent.Find("Training");
        trainingDrop = train.Find("TrainingDropdown").GetComponent<PopupDropdown>();
        trainingDrop.EnsureVisuals("Instructions");
        trainingInfo = train.Find("TrainingInfo").GetComponent<Text>();
        trainingInfo.text = "Select a Signal to view it's default frequency positions in the LOFAR window(s)";
        PopulateTraining();
        train.gameObject.SetActive(phase.TrainingAreaEnabled == YesNo.Yes);

        var alert = rightContent.Find("Alerts");
        alertText = alert.Find("AlertText").GetComponent<Text>();
        alert.gameObject.SetActive(phase.AlertsEnabled == YesNo.Yes);

        var cls = rightContent.Find("Classification");
        classGrid = cls.Find("ClassGrid");
        ClearChildren(classGrid);
        int classRows = Mathf.Max(1, Mathf.CeilToInt(phase.ClassificationOrder.Count / 3f));
        UIFactory.Size(classGrid as RectTransform, classRows * 43 + 4);

        confirm = cls.Find("ConfirmButton").GetComponent<Button>();
        confirm.onClick.RemoveAllListeners();
        confirm.onClick.AddListener(Confirm);
        confirm.interactable = false;

        classButtons.Clear();
        foreach (var c in phase.ClassificationOrder) {
            var name = c;
            // Match Confirm's base visual style and font size. Selection/training highlights are overlays on that style.
            var b = UIFactory.Button(c, classGrid, () => ChooseClass(name), 17);
            if (confirm.targetGraphic && b.targetGraphic) b.targetGraphic.color = confirm.targetGraphic.color;
            b.colors = confirm.colors;
            var nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            classButtons.Add(b);
        }
        trainingClassification = null;
        RefreshClassButtonAppearance();

        confidenceRow = cls.Find("ConfidenceRow");
        foreach(Transform child in confidenceRow)if(child.name!="ConfidenceHighlight"){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        confidence.Clear();
        var group = confidenceRow.GetComponent<ToggleGroup>() ?? confidenceRow.gameObject.AddComponent<ToggleGroup>();
        group.allowSwitchOff = true;
        for (int i = 1; i <= 4; i++) {
            int v = i;
            var tg = UIFactory.RadioToggle(i.ToString(), confidenceRow);
            tg.group = group;
            tg.SetIsOnWithoutNotify(false);
            tg.interactable = false;
            tg.onValueChanged.AddListener(on => { if (on) Confidence(v); });
            UIFactory.Size(tg, 42, 76);
            confidence.Add(tg);
        }

        confidenceHighlight = UIFactory.ConfidenceHighlight(confidenceRow);

        var feedback = rightContent.Find("Feedback");
        var feedbackBox = feedback.Find("FeedbackBody/FeedbackBox");
        feedbackText = feedbackBox.Find("FeedbackText").GetComponent<Text>();
        EnsureFeedbackIcons(feedbackBox);
        tallyText = feedback.Find("FeedbackBody/TallyText").GetComponent<Text>();
        feedbackBox.gameObject.SetActive(phase.FeedbackEnabled == YesNo.Yes);
        tallyText.gameObject.SetActive(phase.ClassificationTallyEnabled == YesNo.Yes);
        feedback.gameObject.SetActive(phase.FeedbackEnabled == YesNo.Yes || phase.ClassificationTallyEnabled == YesNo.Yes);
        feedbackText.text = string.Empty;
        feedbackText.color = Color.white;
        SetFeedbackIcon(null);
        UpdateTally();

        awaitingConfidence = false;
        SetClassificationEnabled(false);
    }

    void PopulateTraining() {
        trainingSignals.Clear();
        trainingSignals.AddRange(phase.PhaseSignalDefinitions
            .Where(s => s.TrainingAllowed == YesNo.Yes)
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase));

        var options = new List<string> { "Instructions" };
        options.AddRange(trainingSignals.Select(s => $"{s.Name} - Classification: {s.Classification}"));
        trainingDrop.ClearValueChangedListeners();
        trainingDrop.SetOptions(options, 0, false);
        trainingDrop.ValueChanged += TrainingChanged;
    }

    void TrainingChanged(int ix) {
        foreach (var l in lofars) l.ClearCarets();
        trainingClassification = null;
        // Keep the explanatory text unchanged; classification is part of each dropdown option.
        trainingInfo.text = "Select a Signal to view it's default frequency positions in the LOFAR window(s)";
        if (ix > 0 && ix - 1 < trainingSignals.Count) {
            var signal = trainingSignals[ix - 1];
            trainingClassification = signal.Classification;
            for (int i = 0; i < lofars.Count; i++) {
                var v = phase.LOFARViews[i];
                var ns = signal.FreqTuples.Where(f => f.Frequency >= v.HzStart && f.Frequency <= v.HzEnd)
                    .Select(f => (f.Frequency - v.HzStart) / (float)Mathf.Max(1, v.HzEnd - v.HzStart));
                lofars[i].ShowCarets(ns);
            }
        }
        RefreshClassButtonAppearance();
    }

    void RefreshClassButtonAppearance() {
        Color confirmBase = confirm && confirm.targetGraphic ? confirm.targetGraphic.color : new Color(.20f, .25f, .30f, 1f);
        ColorBlock confirmColors = confirm ? confirm.colors : ColorBlock.defaultColorBlock;

        for (int i = 0; i < classButtons.Count; i++) {
            var b = classButtons[i];
            string classification = i < phase.ClassificationOrder.Count ? phase.ClassificationOrder[i] : "";
            bool isTraining = !string.IsNullOrWhiteSpace(trainingClassification) && classification == trainingClassification;
            bool isSelected = !string.IsNullOrWhiteSpace(selectedClass) && classification == selectedClass;

            Color baseColor = isSelected
                ? new Color(.10f, .48f, .72f, 1f)
                : isTraining ? new Color(.52f, .48f, .12f, 1f)
                : confirmBase;

            if (b.targetGraphic) b.targetGraphic.color = baseColor;

            // Selection color is applied directly above. Do not let Unity's EventSystem
            // leave a persistent Selected-state tint/ring on buttons that were clicked earlier.
            var colors = confirmColors;
            colors.normalColor = Color.white;
            colors.selectedColor = Color.white;
            if (isSelected && !b.interactable) colors.disabledColor = Color.white;
            b.colors = colors;
        }
    }

    void HookRuntime() {
        rt.PhaseTransition += OnTransition;
        rt.SignalStarted += s => {
            signalsStartedTotal++;
            phaseSignals++;
            var e = ResultEvent.Create(rt, "Signal_Start");
            e.Signal_Type = s.SignalType;
            e.Signal_ID = s.ID;
            e.Signal_Bearing = s.Bearing.ToString("0.###", CultureInfo.InvariantCulture);
            e.Signal_Width = s.SignalStrength.Width.ToString("0.###", CultureInfo.InvariantCulture);
            e.Signal_Alpha = s.SignalStrength.Alpha.ToString("0.###", CultureInfo.InvariantCulture);
            recorder.Record(e);
            UpdateTally();
        };
        rt.SignalEnded += s => {
            var e = ResultEvent.Create(rt, "Signal_End");
            e.Signal_Type = s.SignalType;
            e.Signal_ID = s.ID;
            recorder.Record(e);
        };
        rt.AlertShown += a => ShowAlert(a, "Alert_Shown");
    }

    void ShowAlert(ResolvedAlert a, string eventType, string commandId = null) {
        if (phase.AlertsEnabled != YesNo.Yes) return;
        alerts.Insert(0, new ActiveAlertLine { alert = a, expires = rt.PhaseElapsedSec + a.DurationSec });
        var e = ResultEvent.Create(rt, eventType);
        e.Alert_Type = a.Type; e.Alert_Text = a.Text;
        e.Alert_Bearing = a.Bearing.ToString("D3", CultureInfo.InvariantCulture);
        e.Alert_SignalId = a.SignalID; e.LslCommandId = commandId;
        recorder.Record(e);
        // Treat all alert content literally, including external '<' and '>' characters.
        alertText.supportRichText = false;
        RefreshAlerts();
    }

    static string CommandText(JToken value, int limit) {
        string text = value?.Type == JTokenType.String ? (string)value : "";
        return text.Length > limit ? text.Substring(0, limit) : text;
    }

    void DrainLslCommands() {
        var service = LslService.Instance;
        if (!service || !recordingReady || rt.State == RunState.Ended) return;
        for (int i = 0; i < 32 && service.TryReadCommand(out string raw); i++) {
            JObject command;
            try {
                if (raw.Length > 8192) throw new FormatException("Command exceeds 8192 characters.");
                command = JObject.Parse(raw);
            } catch (Exception) {
                var invalid = ResultEvent.Create(rt, "LSL_Command");
                invalid.Alert_Type = "Rejected:Invalid";
                recorder.Record(invalid);
                Debug.LogWarning("LSL ignored malformed command.");
                continue;
            }
            string cmd = CommandText(command["cmd"], 32);
            var e = ResultEvent.Create(rt, "LSL_Command");
            e.LslCommandId = CommandText(command["id"], 200);
            e.Alert_Text = CommandText(command["text"], 200);
            e.Alert_Type = cmd;
            string rejected = null;
            bool buttonEnabled = startPause.interactable && startPause.gameObject.activeInHierarchy && !instructionsOpen;
            switch (cmd) {
                case "start":
                case "pause":
                case "resume":
                    bool applicable = cmd == "start" ? rt.State == RunState.Ready : cmd == "pause" ? rt.State == RunState.Running && !phase.DisablePauseAndExit : rt.State == RunState.Paused;
                    if (buttonEnabled && applicable) StartPause();
                    else rejected = "Disabled";
                    break;
                case "marker":
                    e.EventType = "LSL_Marker";
                    break;
                case "alert":
                    double bearing = 0, duration = phase.AlertDurationSec;
                    bool valid = !string.IsNullOrWhiteSpace(e.Alert_Text)
                        && command["bearing"] != null
                        && (command["bearing"].Type == JTokenType.Integer || command["bearing"].Type == JTokenType.Float)
                        && double.TryParse(command["bearing"].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out bearing)
                        && !double.IsNaN(bearing) && !double.IsInfinity(bearing);
                    if (command["durationSec"] != null)
                        valid &= (command["durationSec"].Type == JTokenType.Integer || command["durationSec"].Type == JTokenType.Float)
                            && double.TryParse(command["durationSec"].ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out duration)
                            && !double.IsNaN(duration) && !double.IsInfinity(duration);
                    if (!valid) rejected = "Invalid";
                    else if (rt.State != RunState.Running) rejected = rt.State.ToString();
                    else if (phase.AlertsEnabled != YesNo.Yes || !rt.Experiment.LslAllowExternalAlerts) rejected = "AlertsDisabled";
                    else {
                        var a = new ResolvedAlert {
                            Text = e.Alert_Text,
                            Bearing = (int)((bearing % 360 + 360) % 360),
                            Type = CommandText(command["type"], 200),
                            SignalID = CommandText(command["signalId"], 200),
                            DurationSec = (float)Math.Max(1, Math.Min(600, duration))
                        };
                        if (string.IsNullOrEmpty(a.Type)) a.Type = "EXTERNAL";
                        ShowAlert(a, "LSL_Alert_Shown", e.LslCommandId);
                    }
                    break;
                default: rejected = "Invalid"; break;
            }
            if (rejected != null) {
                e.Alert_Type = "Rejected:" + rejected;
                Debug.LogWarning("LSL command " + cmd + " " + e.Alert_Type);
            }
            recorder.Record(e);
        }
    }

    void ConfigurePhase() {
        phase = rt.Phase;
        if (phase.Index != configuredPhaseIndex) {
            configuredPhaseIndex = phase.Index;
            phaseSignals = 0;
            if (phase.ResetScoreWhenPhaseStarts) shownCorrect = shownPartial = shownIncorrect = 0;
        }
        BuildDisplays();
        BuildRight();
        audioService.SetBackground(AppState.SelectedPackage, phase.BackgroundAudio, phase.BackgroundAudioVolume, rt.State == RunState.Running);
        UpdatePhaseText();
        alerts.Clear();
        RefreshAlerts();
        ClearSelection(false);
        RebuildLofarHistory();
        RefreshPhaseControls();
    }

    void OnTransition(PhaseTransitionReason r) {
        string et = r switch {
            PhaseTransitionReason.Start => "EXP_Started",
            PhaseTransitionReason.AutoPause => "EXP_AutoPaused",
            PhaseTransitionReason.Pause => "EXP_Paused",
            PhaseTransitionReason.Resume => "EXP_Resumed",
            _ => "EXP_Ended"
        };
        recorder.Record(ResultEvent.Create(rt, et));
        // The runtime has already advanced PhaseIndex; `phase` is still the phase that just ended.
        if (r == PhaseTransitionReason.End || rt.PhaseIndex != phase.Index) RecordPhaseScore();
        if (r == PhaseTransitionReason.Start || r == PhaseTransitionReason.Resume || r == PhaseTransitionReason.End) CancelCountdown();
        if (r == PhaseTransitionReason.Start || r == PhaseTransitionReason.AutoPause) LslService.Instance?.Axes(rt);
        if (r == PhaseTransitionReason.End) {
            audioService.StopAll();
            startPause.interactable = false;
            startPause.GetComponentInChildren<Text>().text = "Ended";
            exit.interactable = false;
            RefreshPhaseControls();
            // Only natural completion of the final phase reaches here, so aborted runs never get a code.
            // External studies ignore the experiment's ShowCompletionCode: the server issues the study's code
            // after the final run is saved (see ShowExternalStudyEnded).
            if (!AppState.ExternalStudyActive && AppState.ResolvedExperiment.ShowCompletionCode == YesNo.Yes && string.IsNullOrEmpty(completionCode)) {
                completionCode = ResultRecorder.NewCompletionCode();
                var code = ResultEvent.Create(rt, "Completion_Code");
                code.Alert_Text = completionCode;
                recorder.Record(code);
                recorder.SetCompletionCode(completionCode);
            }
            FinishCompletedRun();
            return;
        }
        if (r == PhaseTransitionReason.Start) {
            if (rt.PhaseIndex != phase.Index) ConfigurePhase();
            audioService.ResumeAll();
            startPause.GetComponentInChildren<Text>().text = "Pause";
            exit.interactable = false;
        } else if (r == PhaseTransitionReason.AutoPause) {
            ConfigurePhase();
            audioService.PauseAll();
            startPause.GetComponentInChildren<Text>().text = "Resume";
            exit.interactable = true;
            BeginAutoStartCountdown();
            if(phase.AutoShowInstructions) ShowInstructions(true);
        } else if (r == PhaseTransitionReason.Pause) {
            audioService.PauseAll();
            startPause.GetComponentInChildren<Text>().text = "Resume";
            exit.interactable = true;
        } else if (r == PhaseTransitionReason.Resume) {
            audioService.ResumeAll();
            startPause.GetComponentInChildren<Text>().text = "Pause";
            exit.interactable = false;
        }
        RefreshPhaseControls();
    }

    void RefreshPhaseControls() {
        startPause.gameObject.SetActive(!phase.DisablePauseAndExit || rt.State!=RunState.Running);
        exit.gameObject.SetActive(!phase.DisablePauseAndExit || rt.State==RunState.Ready || rt.State==RunState.Ended);
        instructionsButton.gameObject.SetActive(!string.IsNullOrWhiteSpace(phase.InstructionsFile));
        instructionsButton.interactable=recordingReady && rt.State!=RunState.Running && !instructionsOpen;
    }

    void ShowInstructions(bool automatic) {
        if(!recordingReady || instructionsOpen || rt.State==RunState.Running || string.IsNullOrWhiteSpace(phase.InstructionsFile))return;
        instructionsOpen=true; startPause.interactable=false; RefreshPhaseControls();
        recorder.Record(ResultEvent.Create(rt,"Instructions_Opened"));
        openOverlay=InstructionsOverlay.Show(Manager.Root,AppState.SelectedPackage,phase.InstructionsFile,()=>{
            instructionsOpen=false; openOverlay=null; recorder.Record(ResultEvent.Create(rt,"Instructions_Closed")); startPause.interactable=rt.State!=RunState.Ended; RefreshPhaseControls();
            // Closing during an AutoStart countdown starts the phase immediately (the countdown is a maximum wait).
            if((automatic || countdownLeft>=0) && phase.AutoStart==YesNo.Yes && (rt.State==RunState.Ready || rt.State==RunState.Paused))StartPause();
        },(type,path,position)=>{ var e=ResultEvent.Create(rt,type); e.Alert_Type=path; e.Alert_Text=position.ToString("F3",System.Globalization.CultureInfo.InvariantCulture); recorder.Record(e); },
        url=>{ var e=ResultEvent.Create(rt,"Instructions_LinkOpened"); e.Alert_Text=url; recorder.Record(e); });
        if(countdownLeft>=0 && countdownBanner) countdownBanner.SetAsLastSibling();
    }

    void BeginAutoStartCountdown() {
        if(phase.AutoStart!=YesNo.Yes || phase.AutoStartCountdownSec<=0 || (rt.State!=RunState.Ready && rt.State!=RunState.Paused))return;
        countdownLeft=phase.AutoStartCountdownSec;
        var e=ResultEvent.Create(rt,"AutoStart_Countdown_Started"); e.Alert_Text=phase.AutoStartCountdownSec.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture); recorder.Record(e);
        EnsureCountdownBanner(); countdownBanner.gameObject.SetActive(true); countdownBanner.SetAsLastSibling(); UpdateCountdownText();
    }

    void EnsureCountdownBanner() {
        if(countdownBanner)return;
        var panel=UIFactory.Panel("AutoStartCountdown",Manager.Root,new Color(.06f,.07f,.08f,.96f)); panel.raycastTarget=false;
        countdownBanner=panel.rectTransform; countdownBanner.anchorMin=countdownBanner.anchorMax=new Vector2(.5f,1); countdownBanner.pivot=new Vector2(.5f,1); countdownBanner.sizeDelta=new Vector2(560,44); countdownBanner.anchoredPosition=new Vector2(0,-6);
        var outline=panel.gameObject.AddComponent<Outline>(); outline.effectColor=new Color(1f,.75f,.2f,1); outline.effectDistance=new Vector2(2,-2);
        countdownText=UIFactory.Text("",countdownBanner,20,TextAnchor.MiddleCenter); countdownText.raycastTarget=false;
        var tr=countdownText.rectTransform; tr.anchorMin=Vector2.zero; tr.anchorMax=Vector2.one; tr.offsetMin=tr.offsetMax=Vector2.zero;
    }

    void UpdateCountdownText() {
        if(!countdownText)return;
        countdownText.text=phase.ShowPhaseName==YesNo.Yes?$"Phase {phase.Name} starts automatically in {Clock(Mathf.Ceil(countdownLeft))}":$"Next phase starts automatically in {Clock(Mathf.Ceil(countdownLeft))}";
    }

    // ShowPhaseName=No hides the phase name everywhere the participant can see it.
    void UpdatePhaseText() {
        bool show = phase.ShowPhaseName == YesNo.Yes;
        phaseText.gameObject.SetActive(show);
        phaseText.text = show ? "Phase: " + phase.Name : "";
    }

    void CancelCountdown() {
        countdownLeft=-1;
        if(countdownBanner)countdownBanner.gameObject.SetActive(false);
    }

    void ExpireCountdown() {
        CancelCountdown();
        recorder.Record(ResultEvent.Create(rt,"AutoStart_Countdown_Expired"));
        if(instructionsOpen && openOverlay)openOverlay.Close();
        if(rt.State==RunState.Ready || rt.State==RunState.Paused){ rt.StartOrResume(); RefreshPhaseControls(); }
    }

    void OnDestroy() { if(countdownBanner)Destroy(countdownBanner.gameObject); }

    void StartPause() {
        if(instructionsOpen)return;
        if (rt.State == RunState.Ready || rt.State == RunState.Paused) rt.StartOrResume();
        else if (rt.State == RunState.Running && !phase.DisablePauseAndExit) rt.Pause();
        RefreshPhaseControls();
    }

    void Exit() {
        if(phase.DisablePauseAndExit && rt.State!=RunState.Ready && rt.State!=RunState.Ended)return;
        if (rt.State == RunState.Ended || rt.State == RunState.Ready) {
            audioService.StopAll();
            if (rt.State == RunState.Ready) recorder.Finish(false, "OperatorExitBeforeStart");
            Manager.Selection();
            return;
        }
        if (rt.State == RunState.Paused) {
            // An AutoStart countdown freezes while this confirmation is open.
            exitModalOpen = true;
            Modal.Show(Manager.Root, "Exit experiment", "This experiment has not finished. Preserve it as an aborted run and exit?", () => {
                exitModalOpen = false; CancelCountdown();
                recorder.Finish(false, "OperatorExit");
                audioService.StopAll();
                Manager.Selection();
            }, () => { exitModalOpen = false; }, "Exit", "Cancel");
        }
    }

    void Update() {
        if (rt == null) return;
        if (recordingReady) {
            LslService.Instance?.Tick(rt, recorder, hasSelection ? selectionBearing : float.NaN);
            DrainLslCommands();
        }
        if (lslStatus && LslService.Instance) {
            lslStatus.text = LslService.Instance.Status;
            lslShape.color = LslService.Instance.Enabled ? Color.green : Color.gray;
        }
        float dt = Time.unscaledDeltaTime;
        if (rt.State == RunState.Running) {
            rt.Advance(dt);
            scanAccumulator += dt;
            float scanDt = 1f / Mathf.Max(1, phase.WaterfallScanRateHz);
            while (scanAccumulator >= scanDt && rt.State == RunState.Running) {
                scanAccumulator -= scanDt;
                RenderScan();
                rt.IncrementScan();
            }
            bth?.AdvanceMarkers(dt);
        } else if (rt.State == RunState.Paused) {
            rt.AdvancePausedTime(dt);
        }
        if (countdownLeft >= 0 && !exitModalOpen && recordingReady) {
            countdownLeft -= dt;
            if (countdownLeft <= 0) ExpireCountdown();
            else UpdateCountdownText();
        }
        UpdateTimer();
        ExpireAlerts();
    }

    void UpdateTimer() {
        if (rt == null || phase == null) return;

        bool showElapsed = phase.ShowElapsedTime == YesNo.Yes;
        bool showRemaining = phase.ShowRemainingTime == YesNo.Yes;

        elapsedText.gameObject.SetActive(showElapsed);
        remainingText.gameObject.SetActive(showRemaining);
        elapsedText.text = showElapsed ? "Elapsed " + Clock(rt.ExperimentElapsedSec) : "";
        remainingText.text = showRemaining ? "Remaining " + Clock(rt.Remaining) : "";

        UpdatePhaseText();
    }

    static string Clock(float sec) {
        sec = Mathf.Max(0, sec);
        return $"{Mathf.FloorToInt(sec / 60):00}:{Mathf.FloorToInt(sec % 60):00}";
    }

    void RenderScan() {
        var active = rt.Active();
        var bthLine = BthLine(active, 1024, rt.ScanIndex);
        bth.PushScanline(bthLine, phase.WaterfallPalette);
        List<ResolvedSignal> sources;
        if (hasSelection)
            sources = CurrentSignalsInSelection(active);
        else if (phase.HideLofarSignalsIfNoSelectedBTH == YesNo.Yes)
            sources = new List<ResolvedSignal>();
        else
            sources = active.Where(a => BearingInView(a.Bearing)).Select(a => a.Definition).ToList();
        var lines = new List<float[]>(lofars.Count);
        for (int i = 0; i < lofars.Count; i++) {
            var line = LofarLine(sources, phase.LOFARViews[i], 1024, i, rt.ScanIndex);
            lines.Add(line);
            lofars[i].PushScanline(line, phase.WaterfallPalette);
        }
        LslService.Instance?.PublishScans(rt, bthLine, lines);
    }

    float[] BthLine(List<ActiveSignal> active, int n, long scanIndex) {
        var o = NoiseLine(n, -1, scanIndex, phase.BackgroundNoise);
        float span = WaterfallDisplay.AngleSpan(phase.BTHView.DegStart, phase.BTHView.DegEnd);
        foreach (var a in active) {
            float jitter = (float)(
                DeterministicNoise.Smooth(AppState.LoadedDefinition.ExperimentSettings.RandomizationSeed, phase.Index, a.Definition.ID, -1, scanIndex, 1, 17) * phase.JitterFactor * 1.4
                + DeterministicNoise.Signed(AppState.LoadedDefinition.ExperimentSettings.RandomizationSeed, phase.Index, a.Definition.ID, -1, scanIndex, 2) * phase.JitterFactor * .25);
            float center = ExperimentResolver.Norm(a.Bearing + jitter);
            float sigma = Mathf.Max(.4f, a.Definition.SignalStrength.Width / 2.355f);
            for (int x = 0; x < n; x++) {
                float bearing = ExperimentResolver.Norm(phase.BTHView.DegStart + span * x / (n - 1f));
                float d = CircularDistance(bearing, center);
                float e = Mathf.Exp(-.5f * (d * d) / (sigma * sigma)) * a.Definition.SignalStrength.Alpha;
                o[x] = Mathf.Clamp01(o[x] + e);
            }
        }
        return o;
    }

    float[] LofarLine(List<ResolvedSignal> signals, LOFARView v, int n, int wi, long scanIndex) {
        var o = NoiseLine(n, wi, scanIndex, signals.Count==0 ? phase.LoFarBackgroundNoise : signals.Max(s=>s.LoFarBackgroundNoise ?? phase.LoFarBackgroundNoise));
        float hzSpan = Mathf.Max(.001f, v.HzEnd - v.HzStart);
        foreach (var s in signals) {
            foreach (var f in s.FreqTuples) {
                float slow = (float)DeterministicNoise.Smooth(AppState.LoadedDefinition.ExperimentSettings.RandomizationSeed, phase.Index, s.ID, wi, scanIndex, 10, 31);
                float fast = (float)DeterministicNoise.Signed(AppState.LoadedDefinition.ExperimentSettings.RandomizationSeed, phase.Index, s.ID, wi, scanIndex, 11);
                float center = f.Frequency + (slow * .65f + fast * .15f) * (s.LoFarJitterFactor ?? phase.LoFarJitterFactor) * Mathf.Max(1, f.Width);
                float sigma = Mathf.Max(.35f, f.Width / 2.355f);
                // Gaussian energy beyond four sigma is visually negligible. Limiting the
                // pixel range makes full-history reconstruction fast enough for interaction.
                float lowHz = center - 4f * sigma;
                float highHz = center + 4f * sigma;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((lowHz - v.HzStart) / hzSpan * (n - 1)), 0, n - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((highHz - v.HzStart) / hzSpan * (n - 1)), 0, n - 1);
                if (highHz < v.HzStart || lowHz > v.HzEnd || x1 < x0) continue;
                for (int x = x0; x <= x1; x++) {
                    float hz = Mathf.Lerp(v.HzStart, v.HzEnd, x / (n - 1f));
                    float d = hz - center;
                    float e = Mathf.Exp(-.5f * d * d / (sigma * sigma)) * f.Alpha;
                    o[x] = Mathf.Clamp01(o[x] + e);
                }
            }
        }
        return o;
    }

    float[] NoiseLine(int n, int waterfall, long scanIndex, float noiseLevel) {
        var o = new float[n];
        int bandGroup = -1;
        double band = 0;
        for (int x = 0; x < n; x++) {
            int g = x / 32;
            if (g != bandGroup) {
                bandGroup = g;
                band = DeterministicNoise.Smooth(AppState.LoadedDefinition.ExperimentSettings.RandomizationSeed, phase.Index, "BACKGROUND", waterfall, scanIndex, 2000 + g, 23);
            }
            double grain = DeterministicNoise.Unit(AppState.LoadedDefinition.ExperimentSettings.RandomizationSeed, phase.Index, "BACKGROUND", waterfall, scanIndex, x);
            o[x] = Mathf.Clamp01(noiseLevel * (.25f + (float)grain * .65f + (float)(band * .1)));
        }
        return o;
    }

    void ResetClassification() {
        awaitingConfidence = false;
        SetClassificationEnabled(true);
        selectedClass = null;
        RefreshClassButtonAppearance();
        confirm.interactable = false;
        foreach (var t in confidence) {
            t.isOn = false;
            t.interactable = false;
        }
        if(confidenceHighlight)confidenceHighlight.SetActive(false);
    }

    void OnBthClick(float n) {
        if (rt.State != RunState.Running) return;
        float span = WaterfallDisplay.AngleSpan(phase.BTHView.DegStart, phase.BTHView.DegEnd);
        selectionBearing = ExperimentResolver.Norm(phase.BTHView.DegStart + span * n);
        hasSelection = true;
        if (clearSelectionButton) clearSelectionButton.interactable = true;
        float nw = phase.BTHView.SelectionWidth / span;
        bth.ShowBearingSelection(n, nw);
        // Classification is based on every signal track still visible anywhere in the
        // BTH history window, not only signals that are actively transmitting now.
        selectedSignals = SignalsVisibleInSelection();

        var e = ResultEvent.Create(rt, "BTH_Selection");
        e.BTH_SelectedSignals = ResultEvent.JoinSignals(selectedSignals);
        e.BTH_SelectedBearing = SelectedBearingText();
        recorder.Record(e);

        ResetClassification();

        // Reconstruct the complete visible LOFAR time window for this bearing aperture.
        // Past scanlines remain historical rather than restarting at the top.
        RebuildLofarHistory();

        // Background audio is an independent channel and continues playing while
        // selected-signal audio is active. BTHOverlapAudio controls only the
        // multiple-contact case: one selected signal always plays when signal
        // audio is enabled; multiple selected signals play together only when
        // overlap audio is enabled.
        if (phase.SignalAudioEnabled == YesNo.Yes && selectedSignals.Count == 1)
            audioService.PlaySelected(AppState.SelectedPackage, selectedSignals);
        else if (phase.SignalAudioEnabled == YesNo.Yes && selectedSignals.Count > 1 && phase.BTHOverlapAudio == YesNo.Yes)
            audioService.PlaySelected(AppState.SelectedPackage, selectedSignals);
        else
            audioService.StopSignalAudio();
    }

    List<ResolvedSignal> CurrentSignalsInSelection(List<ActiveSignal> active) =>
        active.Where(a => CircularDistance(a.Bearing, selectionBearing) <= a.Definition.SignalStrength.Width / 2 + phase.BTHView.SelectionWidth / 2)
              .Select(a => a.Definition).ToList();

    List<ResolvedSignal> SignalsVisibleInSelection() {
        var result = new List<ResolvedSignal>();
        float historySec = BthHistorySec();
        float visibleStart = rt.PhaseElapsedSec - historySec;
        float visibleEnd = rt.PhaseElapsedSec;
        float scanDt = 1f / Mathf.Max(1f, phase.WaterfallScanRateHz);

        foreach (var s in phase.Signals) {
            float start = Mathf.Max(s.AppearSec, visibleStart);
            float end = Mathf.Min(s.AppearSec + s.DurationSec, visibleEnd);
            if (end < start - .0001f) continue;

            int samples = Mathf.Max(1, Mathf.CeilToInt((end - start) / scanDt));
            bool hit = false;
            for (int i = 0; i <= samples; i++) {
                float t = samples == 0 ? start : Mathf.Lerp(start, end, i / (float)samples);
                float age = t - s.AppearSec;
                float bearing = ExperimentResolver.Norm(s.Bearing + s.RateDegSec * age);
                if (CircularDistance(bearing, selectionBearing) <= s.SignalStrength.Width / 2 + phase.BTHView.SelectionWidth / 2) {
                    hit = true;
                    break;
                }
            }
            if (hit) result.Add(s);
        }
        return result;
    }

    float BthHistorySec() => Mathf.Max(1f, Mathf.Abs(phase.BTHView.TimeEnd - phase.BTHView.TimeStart));

    List<ResolvedSignal> LofarSourcesAt(float phaseElapsed) {
        var result = new List<ResolvedSignal>();
        if (phaseElapsed < 0) return result;
        foreach (var s in phase.Signals) {
            float age = phaseElapsed - s.AppearSec;
            if (age < 0 || age > s.DurationSec) continue;
            float bearing = ExperimentResolver.Norm(s.Bearing + s.RateDegSec * age);
            bool include = hasSelection
                ? CircularDistance(bearing, selectionBearing) <= s.SignalStrength.Width / 2 + phase.BTHView.SelectionWidth / 2
                : phase.HideLofarSignalsIfNoSelectedBTH == YesNo.No && BearingInView(bearing);
            if (include) result.Add(s);
        }
        return result;
    }

    void RebuildLofarHistory() {
        if (phase == null || rt == null || lofars.Count == 0) return;
        float scanRate = Mathf.Max(1f, phase.WaterfallScanRateHz);
        long phaseStartScan = rt.ScanIndex - (long)Math.Floor(rt.PhaseElapsedSec * scanRate);

        for (int i = 0; i < lofars.Count; i++) {
            var display = lofars[i];
            var view = phase.LOFARViews[i];
            int rows = Mathf.Max(2, display.HistoryRows);
            float historySec = Mathf.Max(1f, view.TimeEnd - view.TimeStart);
            var history = new List<float[]>(rows);

            // WaterfallDisplay.ReplaceHistory expects oldest row first, newest last.
            for (int row = 0; row < rows; row++) {
                float age = historySec * (rows - 1 - row) / (rows - 1f);
                float historicalPhaseTime = rt.PhaseElapsedSec - age;
                long historicalScan = phaseStartScan + (long)Math.Floor(historicalPhaseTime * scanRate);
                var sources = LofarSourcesAt(historicalPhaseTime);
                history.Add(LofarLine(sources, view, 1024, i, historicalScan));
            }
            display.ReplaceHistory(history, phase.WaterfallPalette);
        }
    }

    void SetClassificationEnabled(bool on) {
        foreach (var b in classButtons) b.interactable = on;
    }

    void ChooseClass(string c) {
        if (!hasSelection || awaitingConfidence) return;
        selectedClass = c;
        selectedCorrect = ClassificationScorer.Score(c, selectedSignals);
        RefreshClassButtonAppearance();
        confirm.interactable = true;
        recorder.Record(ClassificationEvent("Class_Chosen"));
    }

    void Confirm() {
        if (!hasSelection || string.IsNullOrWhiteSpace(selectedClass) || awaitingConfidence) return;
        recorder.Record(ClassificationEvent("Class_Confirmed"));
        awaitingConfidence = true;
        if(confidenceHighlight)confidenceHighlight.SetActive(true);
        SetClassificationEnabled(false);
        confirm.interactable = false;
        foreach (var t in confidence) t.interactable = true;
    }

    ResultEvent ClassificationEvent(string type) {
        var e = ResultEvent.Create(rt, type);
        e.BTH_SelectedSignals = ResultEvent.JoinSignals(selectedSignals);
        e.BTH_SelectedBearing = SelectedBearingText();
        e.Class_Selected = selectedClass;
        e.Class_Types = ResultEvent.JoinClasses(selectedSignals);
        e.Class_Correct = selectedCorrect.ToString();
        return e;
    }

    string SelectedBearingText() => selectionBearing.ToString("0.###", CultureInfo.InvariantCulture);

    void Confidence(int value) {
        // Defensive gate: startup/rebuild ToggleGroup activity must never create research events.
        if (!awaitingConfidence || !hasSelection || string.IsNullOrWhiteSpace(selectedClass)) return;
        awaitingConfidence = false;

        var e = ClassificationEvent("Class_Confidence");
        e.Class_Confidence = value.ToString(CultureInfo.InvariantCulture);
        e.Class_Feedback = phase.FeedbackEnabled == YesNo.Yes
            ? (selectedCorrect == ClassCorrectness.YES ? "CORRECT" : selectedCorrect == ClassCorrectness.PARTIAL ? "PARTIAL" : "INCORRECT")
            : "NONE";
        recorder.Record(e);

        if (selectedCorrect == ClassCorrectness.YES) { correct++; shownCorrect++; }
        else if (selectedCorrect == ClassCorrectness.PARTIAL) { partial++; shownPartial++; }
        else { incorrect++; shownIncorrect++; }
        if (phase.FeedbackEnabled == YesNo.Yes) StartCoroutine(FeedbackFlash(selectedCorrect));
        UpdateTally();

        float span = WaterfallDisplay.AngleSpan(phase.BTHView.DegStart, phase.BTHView.DegEnd);
        float n = UnwrapFromStart(selectionBearing, phase.BTHView.DegStart) / span;

        // The S marker represents the classification of the selected visible track(s).
        // Keep it until the latest selected signal has completely drained from the BTH.
        float markerLife = BthHistorySec();
        if (selectedSignals.Count > 0) {
            float lastVisible = selectedSignals.Max(s => s.AppearSec + s.DurationSec)
                + BthHistorySec()
                + 1f / Mathf.Max(1f, phase.WaterfallScanRateHz);
            markerLife = Mathf.Max(1f / Mathf.Max(1f, phase.WaterfallScanRateHz), lastVisible - rt.PhaseElapsedSec);
        }
        bth.AddSMarker(n, markerLife);
        if(phase.DeselectBTHSignalAfterClassification)ClearSelection();else ResetClassification();
    }

    void EnsureFeedbackIcons(Transform feedbackBox) {
        var existing = feedbackBox.Find("FeedbackIconRoot");
        GameObject root;
        if (existing) root = existing.gameObject;
        else {
            root = UIFactory.GO("FeedbackIconRoot", feedbackBox);
            var rr = (RectTransform)root.transform;
            rr.anchorMin = rr.anchorMax = new Vector2(0, .5f);
            rr.pivot = new Vector2(0, .5f);
            rr.sizeDelta = new Vector2(44, 44);
            rr.anchoredPosition = new Vector2(8, 0);
        }

        feedbackCorrectIcon = root.transform.Find("Correct")?.gameObject;
        if (!feedbackCorrectIcon) {
            feedbackCorrectIcon = UIFactory.GO("Correct", root.transform);
            Stretch(feedbackCorrectIcon.transform);
            UIFactory.LineGraphic("Short", feedbackCorrectIcon.transform, Color.green, new Vector2(14, 4), new Vector2(-7, -2), -42);
            UIFactory.LineGraphic("Long", feedbackCorrectIcon.transform, Color.green, new Vector2(28, 4), new Vector2(6, 4), 43);
        }

        feedbackPartialIcon = root.transform.Find("Partial")?.gameObject;
        if (!feedbackPartialIcon) {
            feedbackPartialIcon = UIFactory.GO("Partial", root.transform);
            Stretch(feedbackPartialIcon.transform);
            var yellow = new Color(1f, .82f, .15f, 1f);
            UIFactory.LineGraphic("Left", feedbackPartialIcon.transform, yellow, new Vector2(26, 4), new Vector2(-6, 4), 60);
            UIFactory.LineGraphic("Right", feedbackPartialIcon.transform, yellow, new Vector2(26, 4), new Vector2(6, 4), -60);
            UIFactory.LineGraphic("Bottom", feedbackPartialIcon.transform, yellow, new Vector2(27, 4), new Vector2(0, -8), 0);
        }

        feedbackIncorrectIcon = root.transform.Find("Incorrect")?.gameObject;
        if (!feedbackIncorrectIcon) {
            feedbackIncorrectIcon = UIFactory.GO("Incorrect", root.transform);
            Stretch(feedbackIncorrectIcon.transform);
            UIFactory.LineGraphic("Slash1", feedbackIncorrectIcon.transform, Color.red, new Vector2(32, 4), Vector2.zero, 45);
            UIFactory.LineGraphic("Slash2", feedbackIncorrectIcon.transform, Color.red, new Vector2(32, 4), Vector2.zero, -45);
        }

        // Leave room for the explicit graphic rather than relying on a font glyph.
        feedbackText.rectTransform.offsetMin = new Vector2(54, 4);
        SetFeedbackIcon(null);
    }

    static void Stretch(Transform t) {
        var r = (RectTransform)t;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    void SetFeedbackIcon(ClassCorrectness? c) {
        if (feedbackCorrectIcon) feedbackCorrectIcon.SetActive(c == ClassCorrectness.YES);
        if (feedbackPartialIcon) feedbackPartialIcon.SetActive(c == ClassCorrectness.PARTIAL);
        if (feedbackIncorrectIcon) feedbackIncorrectIcon.SetActive(c == ClassCorrectness.NO);
    }

    System.Collections.IEnumerator FeedbackFlash(ClassCorrectness c) {
        SetFeedbackIcon(c);
        if (c == ClassCorrectness.YES) { feedbackText.text = "CORRECT"; feedbackText.color = Color.green; }
        else if (c == ClassCorrectness.PARTIAL) { feedbackText.text = "PARTIAL"; feedbackText.color = new Color(1f, .82f, .15f, 1f); }
        else { feedbackText.text = "INCORRECT"; feedbackText.color = Color.red; }
        yield return new WaitForSecondsRealtime(1);
        feedbackText.text = "";
        feedbackText.color = Color.white;
        SetFeedbackIcon(null);
    }

    void FinishCompletedRun() {
        recorder.Finish(true, "Completed", (ok, error) => {
            if (!ok) {
                Modal.Show(Manager.Root, "Unable to save completed run",
                    "The result server did not confirm that this run was saved.\n\n" + (error ?? "Unknown error"),
                    FinishCompletedRun, null, "Retry");
                return;
            }

            if (!AppState.ExternalStudyActive) {
                ShowExperimentEnded();
                return;
            }

            if (AppState.IsLocalWebDevelopment) {
                var local = ExternalStudyService.CompleteLocalCurrentStep();
                HandleExternalProgress(local);
            } else {
                StartCoroutine(ExternalStudyService.RefreshProgress(HandleExternalProgress));
            }
        });
    }

    void HandleExternalProgress(ExternalLaunchReply progress) {
        if (progress == null || !progress.ok) {
            Modal.Show(Manager.Root, "External study progress error",
                progress?.message ?? "The next study step could not be determined.",
                () => StartCoroutine(ExternalStudyService.RefreshProgress(HandleExternalProgress)),
                null, "Retry");
            return;
        }

        ExternalStudyService.Apply(progress);
        if (progress.completed) {
            ShowExternalStudyEnded(progress);
            return;
        }

        StartCoroutine(ExternalStudyService.LoadCurrentExperiment(
            () => {
                endPopupShown = false;
                ExternalStudyService.RouteAfterLoad(Manager);
            },
            error => Modal.Show(Manager.Root, "Unable to load next experiment", error,
                () => StartCoroutine(ExternalStudyService.LoadCurrentExperiment(
                    () => ExternalStudyService.RouteAfterLoad(Manager),
                    e => Modal.Show(Manager.Root, "Unable to load next experiment", e))),
                null, "Retry")));
    }

    void ShowExternalStudyEnded(ExternalLaunchReply progress) {
        if (endPopupShown) return;
        endPopupShown = true;

        completionCode = progress.completionCode ?? "";
        if (!string.IsNullOrWhiteSpace(AppState.ExternalDebriefingMarkdown)) {
            // Operator debriefing replaces the standard message; results and then the code follow it.
            string results = AppState.ResolvedExperiment.ShowResultsAtEnd == YesNo.Yes ? ResultsMarkdown(ResultsText(false)) : "";
            CompletionOverlay.Show(Manager.Root, "Study Complete",
                CompletionOverlay.BuildMarkdown(AppState.ExternalDebriefingMarkdown, results, completionCode, progress.completionUrl, progress.testMode),
                completionCode, progress.completionUrl, progress.testMode);
            return;
        }
        string message = "The assigned study sequence is complete.";
        message += CompletionCodeText();
        if (AppState.ResolvedExperiment.ShowResultsAtEnd == YesNo.Yes) message += ResultsText(false);
        if (!string.IsNullOrWhiteSpace(progress.assignmentGroup))
            message += "\n\nAssignment: " + progress.assignmentGroup;
        message += "\n\n" + ExternalStudyService.CompletionClosingLine(progress.completionUrl, progress.testMode, false);

        Modal.Show(Manager.Root, "Study Complete", message,
            () => {
                if (string.IsNullOrWhiteSpace(progress.completionUrl)) return;
                // Modal closes on any button; a test run re-shows the completion popup beneath the test notice.
                if (progress.testMode) { endPopupShown = false; ShowExternalStudyEnded(progress); }
                ExternalStudyService.CompleteStudy(Manager.Root, progress.completionUrl, progress.testMode);
            }, CopyCompletionCode(() => ShowExternalStudyEnded(progress)),
            string.IsNullOrWhiteSpace(progress.completionUrl) ? "OK" : "Complete Study", "Copy Code");
    }

    void ShowExperimentEnded() {
        if (endPopupShown) return;
        endPopupShown = true;

        string message = "The experiment has ended.";
        message += CompletionCodeText();
        if (AppState.ResolvedExperiment.ShowResultsAtEnd == YesNo.Yes) message += ResultsText(true);

        Modal.Show(Manager.Root, "Experiment Ended", message, () => Manager.Selection(), CopyCompletionCode(ShowExperimentEnded), "OK", "Copy Code");
    }

    string CompletionCodeText() => string.IsNullOrEmpty(completionCode) ? "" :
        "\n\nYour completion code is:\n<size=24><b>" + completionCode + "</b></size>\nPlease write it down or press Copy Code before continuing.";

    // Second popup button: copies the code, then re-shows the same popup (Modal closes on any button).
    System.Action CopyCompletionCode(System.Action reshow) => string.IsNullOrEmpty(completionCode) ? null : () => {
        WebBrowserBridge.CopyText(completionCode);
        endPopupShown = false;
        reshow();
    };

    // ResultsText is plain text with "Phase Results" / "Overall Results" / "Results" header lines.
    static string ResultsMarkdown(string text) {
        var sb = new System.Text.StringBuilder();
        foreach (var line in (text ?? "").Trim().Split('\n')) {
            if (line.Length == 0) { sb.Append('\n'); continue; }
            bool header = line == "Results" || line == "Phase Results" || line == "Overall Results";
            sb.Append(header ? "### " + line : line).Append('\n');
        }
        return sb.ToString();
    }

    static float Percent(int value, int total) => total <= 0 ? 0f : value * 100f / total;

    // Snapshot of the feedback tally as displayed when the phase ended (cumulative if the phase did not reset it).
    void RecordPhaseScore() {
        if (phaseScores.Count > phase.Index) return;
        phaseScores.Add(new PhaseScore { name = phase.ShowPhaseName == YesNo.Yes ? phase.Name : "Phase " + (phase.Index + 1), correct = shownCorrect, partial = shownPartial, incorrect = shownIncorrect, signals = phaseSignals });
    }

    string ResultsText(bool includeSignals) {
        var sb = new System.Text.StringBuilder();
        if (phaseScores.Count > 1) {
            sb.Append("\n\nPhase Results");
            foreach (var ps in phaseScores) {
                int n = ps.correct + ps.partial + ps.incorrect;
                sb.Append($"\n{ps.name}: Correct {ps.correct} ({Percent(ps.correct, n):0.0}%), Partial {ps.partial} ({Percent(ps.partial, n):0.0}%), Incorrect {ps.incorrect} ({Percent(ps.incorrect, n):0.0}%), Responses {n}");
                if (includeSignals) sb.Append($", Signals {ps.signals}");
            }
        }
        int responses = correct + partial + incorrect;
        sb.Append(phaseScores.Count > 1 ? "\n\nOverall Results" : "\n\nResults")
            .Append($"\nCorrect: {correct} ({Percent(correct, responses):0.0}%)")
            .Append($"\nPartial: {partial} ({Percent(partial, responses):0.0}%)")
            .Append($"\nIncorrect: {incorrect} ({Percent(incorrect, responses):0.0}%)")
            .Append($"\nResponses: {responses}");
        if (includeSignals) sb.Append($"\nSignals: {signalsStartedTotal}");
        return sb.ToString();
    }

    void UpdateTally() {
        if (tallyText) tallyText.text = $"Correct: {shownCorrect}\nPartial: {shownPartial}\nIncorrect: {shownIncorrect}";
    }

    void ClearSelection(bool rebuildLofar = true) {
        if(confidenceHighlight)confidenceHighlight.SetActive(false);
        bool changed = hasSelection;
        hasSelection = false;
        awaitingConfidence = false;
        if (clearSelectionButton) clearSelectionButton.interactable = false;
        selectedSignals.Clear();
        selectedClass = null;
        RefreshClassButtonAppearance();
        bth?.ClearSelection();
        audioService?.StopSignalAudio();
        SetClassificationEnabled(false);
        if (confirm) confirm.interactable = false;
        foreach (var t in confidence) {
            t.isOn = false;
            t.interactable = false;
        }
        if (changed && rebuildLofar) RebuildLofarHistory();
    }

    void ExpireAlerts() {
        if (alerts.Count == 0) return;
        bool changed = false;
        for (int i = alerts.Count - 1; i >= 0; i--)
            if (rt.PhaseElapsedSec >= alerts[i].expires || alerts[i].alert == null) {
                alerts.RemoveAt(i);
                changed = true;
            }
        if (changed) RefreshAlerts();
    }

    void RefreshAlerts() {
        if (!alertText) return;
        var lines = alerts.Take(5).Select(x => $"{x.alert.Text} at {x.alert.Bearing:D3}").ToList();
        while (lines.Count < 5) lines.Add("");
        alertText.text = string.Join("\n", lines);
    }

    static void ClearChildren(Transform parent) {
        if (!parent) return;
        for (int i = parent.childCount - 1; i >= 0; i--) {
            var g = parent.GetChild(i).gameObject;
            g.SetActive(false);
            UnityEngine.Object.Destroy(g);
        }
    }

    bool BearingInView(float b) {
        float span = WaterfallDisplay.AngleSpan(phase.BTHView.DegStart, phase.BTHView.DegEnd);
        return UnwrapFromStart(b, phase.BTHView.DegStart) <= span + .001f;
    }

    static float UnwrapFromStart(float b, float start) => ExperimentResolver.Norm(b - start);
    static float CircularDistance(float a, float b) {
        float d = Mathf.Abs(ExperimentResolver.Norm(a) - ExperimentResolver.Norm(b));
        return Mathf.Min(d, 360 - d);
    }
}
}
