# Suggested study-validation test plan

Before using the simulator for data collection, exercise the exact Unity build, browser versions, operating systems, GPU families, audio hardware, and server topology intended for the study.

## Deterministic core

- Resolve an experiment twice and compare phase durations, IDs, classifications and inherited fields.
- Evaluate the same deterministic-noise key repeatedly and compare exact floating-point bit patterns on the same runtime.
- Sample bearings/frequencies at predetermined experiment times on Windows, macOS and Web; compare within the study's mathematical tolerance.
- Verify frame drops do not change signal start/end/alert threshold times recorded in the event stream.

## Bearing geometry

- Selection centered near 000 must include contacts on both sides of north.
- BTH views whose end wraps past 360 must display labels modulo 360, with 360 labeled 000.
- A moving contact crossing 359→000 must remain continuous.

## Phase/timing

- Duration equals the largest resolved `AppearSec + DurationSec`.
- First phase waits for Start.
- Incoming `AutoStart=Yes` transitions without operator action.
- Incoming `AutoStart=No` emits automatic pause and waits for Resume.
- Pause freezes experiment/phase clocks, waterfall history, alerts and audio position.

## Classification workflow

- Buttons are disabled without a BTH selection.
- Confirm is disabled until a classification is chosen.
- After Confirm, classification/BTH input is locked until confidence is chosen.
- Confidence produces one response marker, clears selection, and restores the default state.
- YES/PARTIAL/NO is correct for single and overlapping contacts.
- Feedback conveys state with text/shape as well as color.

## Result integrity

- Every run has a unique RunId and separate files.
- Natural final-phase completion is the only path to Completed=true.
- Operator exit and app shutdown preserve an aborted run.
- Web refresh/tab close eventually becomes BrowserDisconnected.
- Retried sequence numbers do not duplicate CSV rows.
- CSV imports correctly into Python/R/Excel with commas, quotes and line breaks in alert text.
- The experiment snapshot and metadata hash correspond to the definition used by the client.

## Accessibility

- Check text scaling and controls at supported window sizes.
- Test Green, Grayscale and Cividis palettes with color-vision-deficiency simulation and, ideally, representative users.
- Ensure no task-critical status is encoded by hue alone.

## Soak/concurrency

- Run several simultaneous browser subjects for longer than the longest intended experiment.
- Exercise experiment/result administration while trials are active.
- Confirm Docker container recreation leaves host Experiments/Results/Config intact.


## fixed30/fixed32 regression checks

- Select several Experiment buttons and verify only the currently selected Experiment has the blue selected background.
- Click several Classification buttons during a run and verify previously selected buttons do not retain Unity's blue focus ring.
- Complete several Confidence selections and verify the radio circles return to their light-gray idle state after each response.
- Author two signal occurrences with the same `Id` in one phase. Verify validation accepts the package and both occurrences independently generate `Signal_Start` and `Signal_End` events.
- Run **Web Local Test (Build and Run)**. Verify Settings is available after local re-authentication and the separate Experiments, Results, External Studies, and Account views open.
- In Local External Studies, create a mapping and open the generated provider URL. Verify Subject ID and experiment assignment are automatic.

## fixed33 external-study assignment tests

### Fixed and persistent assignment

1. Configure one enabled Generic/Prolific mapping in Fixed mode with one group and one experiment.
2. Launch with participant `P001`; verify Login/Startup are bypassed and the configured experiment is loaded.
3. Reload/relaunch with the same participant ID; verify the same group is returned.
4. Change only the participant ID to `P002`; verify a second persistent assignment is created.
5. Confirm run metadata contains provider IDs, ExternalStudyId, AssignmentMode, AssignmentGroup, ExperimentSequence, SequenceIndex, and SequenceCount.

### Random

1. Configure at least two groups in Random mode with weights 1/1, then 2/1.
2. Launch many unique test participant IDs.
3. Verify every participant receives exactly one persistent group; repeated launch of the same ID does not reroll.
4. Verify assignment counts are visible in Settings. Do not require exact equal totals because Random is intentionally independent.

### Balanced Random

1. Configure two equal-weight groups in Balanced Random mode.
2. Launch at least 20 unique participant IDs, including several concurrently from separate browser profiles.
3. Verify assigned totals remain approximately equal and each participant remains in the original group after refresh/relaunch.
4. Repeat with weights 2/1 and verify allocation tracks approximately the configured ratio.

### Counterbalanced sequence

1. Install `ExperimentA` and `ExperimentB`.
2. Configure Counterbalanced groups `AB -> ExperimentA, ExperimentB` and `BA -> ExperimentB, ExperimentA` with equal weights.
3. Launch several unique participants. Verify assignment counts are balanced across AB/BA and each participant starts the first experiment from its assigned sequence.
4. Naturally complete the first experiment. Verify the first run is saved before the assignment advances and SONAR automatically loads/routes to the second experiment.
5. Verify there is no provider completion redirect after step 1.
6. Complete step 2. Verify the assignment is marked Completed and the completion action/redirect appears only now.
7. Verify the two run metadata files share AssignmentGroup/ExperimentSequence and contain SequenceIndex 1 and 2 respectively.
8. Interrupt a participant in the middle, then relaunch using the same participant ID. Verify SONAR returns to the current unfinished sequence step rather than reassigning the participant.

### Configuration protection/security

1. After at least one assignment exists, attempt to edit provider/study ID, mode, group names/weights, or experiment sequence. Verify the server rejects the allocation-definition change.
2. Verify Enabled, Auto Start, Show Instructions, and Completion URL can still be changed.
3. Verify a study with assignments cannot be deleted and can instead be disabled.
4. As a participant, attempt to request another installed experiment definition/assets directly. Verify the API denies access.
5. Add `experiment=AnotherPackage` to a production launch URL. Verify server-side assignment still determines the experiment.
6. Verify an unknown/disabled Provider Study ID produces a readable external-launch error.
7. In Local WebGL mode only, verify `experiment=`, `autostart=`, and `instructions=` development overrides still work.


## Fixed34 external-study test-mode/reset tests

1. Deploy the fixed34 WebGL build and API server while preserving `/data/config`, `/data/experiments`, and `/data/results`.
2. In Settings > External Studies, verify each study shows separate Production and Test assigned/completed counts.
3. Edit a saved Prolific mapping and click **Generate Secure Test URL**. Verify the URL contains `PROLIFIC_PID=SONAR-TEST-...`, the configured `STUDY_ID`, and a `sonar_test_token`.
4. Open the copied URL in a private/incognito window. Complete enough test launches to exercise all groups. Verify only Test counts change and Production counts remain unchanged.
5. For Balanced Random/Counterbalanced modes, verify test allocation balances against Test counts only and does not affect the next production group choice.
6. Complete a test run and verify its `.meta.json` contains `ExternalTestMode: true`.
7. Click **Clear Test Data** and confirm. Verify Test counts return to zero, production counts are unchanged, and the corresponding test CSV/meta/experiment snapshot files are removed.
8. Verify an arbitrary deployed URL containing only `sonar_test=1` is not treated as test mode. A deployed server requires a valid generated `sonar_test_token`.
9. Verify expired/invalid test tokens return a readable authorization error.
10. Before any real recruitment, exercise **Reset Production Data** on a disposable study. Verify the double confirmation and that production assignment counts return to zero. With full reset, verify associated production result files are removed.
11. In Web Local Test, verify `sonar_test=1` uses separate browser-local Test counts and **Clear Test Data** clears only those test assignments.


## Fixed35 External Study save-before-test regression tests

1. Open an existing External Study, uncheck **Enabled**, save, reopen it, check **Enabled**, and click **Save + Generate Secure Test URL** without clicking the separate Save button. Open the generated URL and verify the study starts.
2. Repeat in **Web Local Test** and verify the local test starts and the External Studies list shows the mapping as Enabled after returning to Settings.
3. Create a new External Study and click **Save + Generate Secure Test URL** as the first persistence action. Verify the study is saved and the generated URL launches successfully.
4. Change the Provider Study / Project ID in the editor and immediately use **Save + Generate Secure Test URL**. Verify the generated URL contains the new ID and launches against that new saved ID.
5. Deliberately disable a saved mapping and launch its normal participant URL. Verify the error explicitly says the matching External Study is disabled.
6. Use an unknown Provider Study / Project ID and verify the error explicitly says no matching mapping exists.

## FIXED36 validation

- Validate packages and run Determinism Smoke Test; verify omitted LOFAR overrides preserve existing output.
- Confirm draws a border around confidence controls; confidence and new/cleared selections remove it. With DeselectBTHSignalAfterClassification No (also false), selection, LOFAR and audio persist; default Yes clears them.
- Override DisablePauseAndExit per phase: Pause/Exit disappear during a locked running phase; initial Exit, Start, between-phase Resume and final Exit are available.
- Exercise LOFAR jitter/noise at defaults, phase, signal definition, override and instance levels. BTH must stay unchanged. Check max-of-row noise, empty row fallback, history reconstruction and 0..1 rejection.
- Open long instructions, scroll by wheel and scrollbar, and close. Check phase-specific file and Instructions_Opened/Closed CSV events. The button is left of Start and disabled while Running.
- AutoShowInstructions Yes with AutoStart Yes starts only after Close; AutoStart No waits for Start/Resume. Test first and later phases plus external-study launches.
- Reference a common WAV/MP3 by bare name, `Resources/name` and legacy `Sounds/name`, and verify package-local precedence. Reject traversal/nested common names.
- Unlock Web Settings: password/unlock controls disappear; expired elevation restores them for GET, POST, DELETE and browser uploads.
- Common Resource Files: upload/list (WAV, MP3, PNG, JPG and MP4), duplicate 409, 64 MiB rejection, delete unused, block referenced with package list. Upload a package whose audio is common-only; accept it. Package-local shadowing permits deletion of the common file.
- Settings downloads (FIXED41): Experiments > Download saves `<Package>.zip` containing one `<Package>/` folder with experiment.json, instructions and every Images/Sounds file; re-uploading that ZIP installs unchanged. Common Resource Files > Download saves the original file, including a name with spaces. Results > Download saves `<stem>.zip` containing the run's .csv, .meta.json and .experiment.json; Download Selected includes the same three files per selected run.
- Common Resource Files Play/Pause (sounds only; images and videos show View, which opens a new tab): shows a triangle + "Play" or two bars + "Pause". Pause then Play resumes from the same point; playing another sound stops the first and resets its button; the button resets when the sound ends; leaving the view or deleting/uploading a sound stops playback. An undecodable file shows an error in the status line.
- Remove a result CSV and confirm the result list hides it while SQLite metadata remains. Confirm the 5000 limit applies after missing-file filtering.
- Build and Run local Web: shared audio plays and lists read only. Build desktop: already initialized data roots receive missing bundled sounds without overwriting existing sounds.

## Instruction media (FIXED38)

- Plain `![alt](Images/x.png)` renders unchanged: full width, aspect preserved, scrolls fully when it is the last item.
- Image `{width=50% align=right}`, `{width=300 align=center}` and `{height=200}` render at the expected size and placement. Resize the WebGL browser window and confirm the percentage widths re-fit.
- Video `.mp4` renders at the authored size, alignment and letterboxing. Play/Pause shows both an icon and a text label. Check that the seek bar and time readout work, and that clicking the video toggles playback.
- `autoplay muted loop` plays immediately and loops. `nocontrols` hides the bar. In a browser, autoplay *with* sound may be blocked and must then wait for Play.
- Closing the instructions overlay, or leaving the Instructions scene, stops the video and its audio.
- Missing, invalid or traversal video/image paths show `[Video unavailable: …]` / `[Image unavailable: …]` without breaking the layout.
- In-task overlay: play, pause, seek and finish a video. Check that the CSV contains Video_Played/Paused/Seeked/Ended with the path in Alert_Type and the position in Alert_Text. The pre-task Instructions scene records nothing.
- Repeat on Editor/desktop (file://), Local Web Build and Run, and the deployed server. On the server, `curl -k -I -H "Range: bytes=0-99"` against an `.mp4` asset with a session cookie returns `206` and `Content-Type: video/mp4`, and seeking works in Chrome, Firefox and Safari.

## LSL (FIXED37)

- Run SONAR > Validate LSL Integration (or batch execute SonarTask.EditorTools.SonarLslValidation.Validate). It includes package validation, determinism, resolution/defaults, fixed channel counts/downsampling/NaN padding, marker context/sequence/abort/second-run checks, CSV compatibility and native marker round trip.
- Run `python -m unittest discover -s Tools/LslBridge -p 'test_*.py'` for bridge protocol, invalid frames/config, reconnect/outlet reuse and marker ordering checks.
- Run `node Tools/LslBridge/test_browser.cjs` for browser protocol/backpressure/reconnect checks, and `python Tools/LslBridge/integration_check.py` with bridge requirements installed for real loopback Origin enforcement, startup marker retention, four LSL outlets and inbound control.
- With LslDemo, start example_consumer.py and LabRecorder before starting the run. Compare CSV events to markers by seq and runId; check Run_Begin before EXP_Started. Exit while paused and verify Run_Finished completed=false/reason=OperatorExit. Run a different package without restarting and check context changes.
- Verify state channel order and rate (limited by frame rate), paused flag, and SelectedBearing=NaN after clearing selection. Use example_waterfall_viewer.py to compare displayed BTH/LOFAR intensities, BTH-selection changes, phase axes and differing LOFAR view counts. Repeat the same seed/input sequence and compare waterfall samples by (PhaseIndex, ScanIndex).
- Send start/pause/resume/marker through example_controller.py; check button availability, instructions overlay and DisablePauseAndExit gates. Each accepted command must record LSL_Command/LSL_Marker. Unknown/malformed commands must not affect the model.
- Send `alert "Contact" 135 --duration 10`; verify LSL_Alert_Shown and Alert_* values, panel insertion and expiry. Test paused/ready/alerts-disabled/external-alerts-disabled rejection, missing text/bearing, malformed and nonfinite numbers, wrapped bearings, clamped durations, long text, `<b>x</b>` literal display and echoed correlation id.
- On local WebGL and the deployed HTTPS origin, test Origin allowlist and local-network permission on each supported browser. Kill/restart the bridge mid-run: CSV remains complete, LSL_Disconnected/LSL_Connected mark the gap and reconnect occurs automatically. Saturate waterfall transmission and check latency does not grow; connected marker ordering must remain intact.
- Verify Off, missing native library, missing bridge and failed control discovery do not stop/delay the simulation. Run the determinism smoke test with LSL on/off and no commands.
- On Windows Editor/player and macOS Editor/player, confirm native plugin load. The included macOS dylib is Intel only: build universal before Apple Silicon validation, verify both architectures, distribution signing and notarization on a Mac.
- Run `dotnet build Server/Sonar.Server` and verify hosted .meta.json retains LslEnabled/LslMode/LslSourceId. Closing a browser tab may prevent Run_Finished delivery; verify server heartbeat abort handling still works.

## AutoStart countdown (FIXED39)

- With `AutoStartCountdownSec` > 0, AutoStart Yes and AutoShowInstructions Yes, the countdown banner is readable above the instruction shade and counts down. On expiry, the overlay closes and the phase starts. The CSV order is `AutoStart_Countdown_Started`, `Instructions_Opened`, `AutoStart_Countdown_Expired`, `Instructions_Closed`, `EXP_Started`/`EXP_Resumed`.
- Close the instructions before expiry: the phase starts immediately and the banner disappears (no Expired event).
- With no instructions: the phase auto-pauses at the boundary, the banner counts down, then the phase resumes. Pressing Resume (or LSL `resume`) early starts it immediately.
- Open the instructions manually during the countdown: the banner stays on top, and expiry closes them and starts the phase.
- Press Exit during the countdown: the countdown freezes while the confirmation is open. Cancel continues it; Exit aborts the run cleanly.
- The first phase with a countdown starts without pressing Start.
- `AutoStartCountdownSec` 0/omitted behaves exactly as before. AutoStart No with a countdown set shows no countdown. Negative or > 3600 values are rejected by Validate All and by Web upload.
- Repeat in a Web Local Test build to confirm the banner renders in WebGL.

## Score reset and phase results (FIXED40)

- In a multi-phase experiment with `ResetScoreWhenPhaseStarts` omitted, classify some signals in phase 1. When phase 2 begins (both AutoStart and auto-pause boundaries), the feedback tally shows 0/0/0.
- Set `ResetScoreWhenPhaseStarts` to `No` on phase 2 only: the tally carries phase 1's counts into phase 2. Set it to `No` in `ExperimentSettings` and `Yes` on one phase: only that phase resets.
- With `ShowResultsAtEnd` Yes, complete the experiment. The popup lists one `Phase Results` line per phase that matches the tally shown at the end of that phase, plus that phase's signal count, then `Overall Results` matching the sum of all classifications in the CSV. A single-phase experiment shows only the original `Results` block.
- Check that the popup text fits on screen with 5+ phases on desktop and in a Web Local Test build.
- An invalid value (for example `"Maybe"`) is rejected by Validate All and by Web upload.

## Completion code (FIXED42)

- With `ShowCompletionCode` omitted or `No`, the end popup shows no code and has only the OK button; `.meta.json` has an empty `CompletionCode` and the CSV has no `Completion_Code` row.
- Set it to `Yes` and complete the experiment on desktop. The popup shows a code like `K7QMX-3PRDA` above any results. **Copy Code** puts it on the clipboard and the popup stays open. The same code is in `.meta.json` `CompletionCode` and in a `Completion_Code` CSV row (in `Alert_Text`) right after `EXP_Ended`.
- Run it again: the code is different.
- Repeat on Web: the code is in the server's `.meta.json` after the run finishes, and **Copy Code** works in the browser.
- Exit the experiment early, or close the tab mid-run: no code is shown or saved.
- An invalid value (for example `"Maybe"`) is rejected by Validate All and by Web upload.

## External-study completion code (FIXED43)

- Settings > External Studies editor: **Fixed completion code** rejects an empty code and accepts `Ab12CD`. The field accepts only letters and numbers, and is disabled unless Fixed is selected. The list row shows `Code: Random`, `Code: <code>` or `No code`.
- On a study that already has assignments, changing Completion Code saves without the "locked" error.
- Two-experiment sequence where both experiments set `ShowCompletionCode` to `Yes`, study set to **Random**: no code appears after experiment 1. The Study Complete popup shows an `XXXXX-XXXXX` code, and Copy Code works before Complete Study redirects. The final run's `.meta.json` has `CompletionCode` and its CSV has exactly one `Completion_Code` row after `EXP_Ended`. Experiment 1's run has no code.
- Reload the page or reopen the launch URL: the same code is shown with Copy Code.
- In the browser's network tools, `/api/external/progress` responses before the final run finishes have an empty `completionCode`.
- **Fixed** `AbC123`: the popup shows `AbC123` exactly. Change the Fixed code afterwards: a participant who already completed still sees `AbC123`.
- **No completion code**: no code is shown, even though the experiments set `ShowCompletionCode` to `Yes`.
- An operator (non-external) run of a package with `ShowCompletionCode` `Yes` still shows its own code.
- Test URL: the code is shown and is stored only in the test assignment.
- Repeat the Random and Fixed cases in **Web Local Test**. The code is also written to the browser console.
- Upgrade an existing server: the API starts against the old `sonar.db`, and existing studies show **No completion code**.

## FIXED44: links, Common Resources, consent form, debriefing

**Markdown links**
- An instructions line with `[SONAR site](https://example.org)` shows bold, colored link text. Clicking it opens a new browser tab in Web, including Web Local Test with popup blocking on. On desktop it opens the system browser. The page stays in place.
- `[x](javascript:alert(1))` and `[x](Images/a.png)` render as plain text and do nothing.
- Opening a link from the in-task overlay writes `Instructions_LinkOpened` with the URL in `Alert_Text`.
- Dragging the scroll view across a link scrolls and does not open it.

**External launch: autoplay and instructions**
- External study with **Show Instructions** on and phase 1 `AutoShowInstructions` Yes: the instructions appear once (the task overlay), not twice.
- With `AutoShowInstructions` off, the Instructions page is still shown before the task.
- Instructions containing an unmuted `autoplay` video, launched from an external test URL with no consent form: a **Ready to Begin** prompt appears. After **Begin**, the video autoplays with sound at normal speed.
- Reload mid-study: the prompt appears again.
- Repeat with a consent form: **I Consent** replaces the prompt.

**Common Resources**
- Upgrade: an existing `Server/Deploy/Sounds` with files is copied into `Deploy/Resources` on API start. An existing desktop `Documents/SonarTask/Sounds` becomes `Resources`. Existing packages using `Sounds/name.wav` still play.
- Upload a PNG and an MP4 in Settings > Common Resource Files. Reference them from `instructions.md` as `![x](Resources/name.png)` and `![v](Resources/name.mp4)`. Both display on Web, in Web Local Test (rebuild after adding them to the project `Resources/`), and on desktop.
- A package file at the same path takes precedence.
- Deleting a common image referenced from any package `.md` returns 409 naming the package. Deleting one referenced only by a Debriefing Message returns 409 naming the study.
- **Validate All** warns about a Markdown image that is in neither the package nor `Resources/`.

**Consent form**
- New unsaved study: Upload PDF says to save first. After saving, upload a PDF. The row shows its name and size, and Consent Form becomes checked. Save.
- Download returns the same file and name. Uploading a renamed `.txt` as `.pdf` is rejected.
- Test URL in a private window:
  - The consent overlay shows the PDF before anything else.
  - **Download Consent Form** saves the original file.
  - **I Consent** continues to the study.
  - `sonar.db` has `consented_utc` on the test assignment, and every result `.meta.json` of that participant has `ConsentedUtc`.
- Reload or reopen the link: consent is not asked again.
- Calling `POST /api/results/runs` for a participant who has not consented returns 403.
- **Remove**: the Consent Form box clears, and new participants are not asked.
- Saving with Consent Form checked and no PDF is refused.
- Repeat in Web Local Test. The form is stored in browser local storage; files over 3 MB are refused.

**Debriefing message**
- Edit: type Markdown with a heading, a list, a link and a `Resources/` image. **Preview** shows it with a sample code. Done, then Save. The list row shows `Debrief`.
- **Upload .md** replaces the text with the file. **Download .md** saves `Debriefing.md` with the same text.
- Text over 64 KB is refused.
- Finish a sequence with Random code and `ShowResultsAtEnd` Yes. The end panel shows, in order, the debriefing, the results, and the code with **Copy Code**. Complete Study redirects.
- Reopening the launch link shows the debriefing and code again.
- With the Debriefing Message cleared, the standard Study Complete popup is unchanged.

**Completion URL in test runs**
- Give a study a Completion URL, then finish a sequence from **Save + Generate Secure Test URL** (server) or **Save + Generate Local Test URL** (Web Local Test).
  - The end screen shows **Complete Study** and a **TEST MODE** line with the URL. It does not say "close this browser tab".
  - **Complete Study** shows a Test Mode notice with the URL. The page does not navigate. **Copy Code** still works.
- Check both end screens: with a Debriefing Message (the scrolling panel) and without one (the Study Complete popup).
- Reopen the test link after finishing. The reload screens show the URL and never navigate.
- A production launch with the same study redirects to the Completion URL.
- A study with no Completion URL still shows "You may now close this browser tab." and an **OK** button.
