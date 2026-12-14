# FIXED43: External Study completion codes

## Study-level completion code

- Settings > External Studies has a new **Completion Code** setting for each study: **No completion code** (default), **Random completion code per participant**, or **Fixed completion code**. The fixed code is typed by the operator, uses 1–32 letters and numbers, and keeps its case.
- The code appears in the existing **Study Complete** popup, with **Copy Code**, when the participant's whole sequence finishes. The External Studies list shows each study's code setting.
- In external-study launches, the experiments' own `ShowCompletionCode` is ignored. Operator runs still use it as before.
- The server issues the code when the final run of the sequence is saved as completed, and stores it on the participant's assignment. The code is sent to the browser only after that point. Reloading the page or reopening the launch link shows the same code again. Changing a Fixed code later does not change codes already issued.
- The final run's `.meta.json` gets `CompletionCode`, and the server appends a `Completion_Code` CSV row after `EXP_Ended` (code in `Alert_Text`, timing columns copied from the preceding row). Any code sent by the browser for an external run is ignored. The CSV header is unchanged.
- Completion Code stays editable after participants have been assigned, like Completion URL.
- Test-mode launches show and save real codes, in the separate test assignments.
- Web Local Test supports the same settings in browser-local storage and logs the issued code to the console.

## Server

- `ExternalStudyConfigDto` has `completionCodeMode` and `completionCode`. `ExternalLaunchReply` has `completionCode`, which is filled only when `completed` is true.
- SQLite: the new columns `external_studies.completion_code_mode`, `external_studies.completion_code`, `external_assignments.completion_code` and `external_test_assignments.completion_code` are added automatically at API startup. Existing studies default to no code.
