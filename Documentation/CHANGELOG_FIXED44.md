# FIXED44: Markdown links, Common Resources, consent form, debriefing message

## Markdown links

- Instruction Markdown supports inline links: `[text](https://example.org)`.
  - Links are drawn bold and colored, so they do not rely on color alone.
  - Clicking opens the URL in a new browser tab, or the system browser on desktop.
  - Only `http`, `https` and `mailto` targets are active. Anything else is shown as plain text.
- On Web the tab opens inside the browser's own click event, so popup blockers do not stop it.
- Links work everywhere the renderer is used: the instructions overlay, the Instructions page, and the new debriefing panel.
- Opening a link from the in-task overlay records `Instructions_LinkOpened`, with the URL in `Alert_Text`. The CSV header is unchanged.

## External launch fixes

- **Autoplay video from an external study link.** Browsers block media with sound until the participant has clicked something on the page, and external launches reached the instructions with no click. While the browser blocked it, Unity's video clock kept running, so the first Play raced forward for a few seconds.
  - External launches now require one click before the study. That is **I Consent** on the consent form, or **Begin** on a short **Ready to Begin** prompt.
  - On WebGL the video player no longer frame-skips to catch up.
  - A Play after a blocked autoplay restarts from the beginning at normal speed.
- **Instructions shown twice.** This happened when a study had **Show Instructions** on and phase 1 had `AutoShowInstructions`. The pre-task Instructions page is now skipped in that case, and the task overlay shows the instructions once. The overlay records events and handles AutoStart.

## Common Resources (renamed from the Sounds library)

- The shared "Sounds" library is now the **Common Resources** library. It holds sounds, images (`.png`, `.jpg`, `.jpeg`) and videos (`.mp4`, `.m4v`, `.webm`, `.mov`).
- Any instruction Markdown can reference common files, for example `![x](Resources/name.png)`. The package file is tried first.
- `Resources/`, a bare name, and the legacy `Sounds/` prefix all resolve, so existing packages keep working.
- Folders:

  | Location | Path |
  |---|---|
  | Repository | `Resources/` (was `Sounds/`) |
  | Desktop | `DataRoot/Resources`. An existing `DataRoot/Sounds` is moved or merged on launch. |
  | Desktop seed | `StreamingAssets/SonarTaskSeed/CommonResources`. Deliberately not named `Resources`, because Unity treats that name under `Assets/` specially. |
  | Server | `/data/resources`, which is `Deploy/Resources` on the host. Files missing there are copied from the legacy `/data/sounds` mount on startup. |
  | Local Web test | `<build>/Resources/index.json` |

- Web Settings:
  - **Common Audio Files** is now **Common Resource Files**, and **Upload Audio** is now **Upload File**.
  - Images and videos have a **View** button.
  - Delete protection now also checks every package `.md` file and every External Study Debriefing Message.
- API routes:
  - `/api/resources/{name}` and `/api/admin/resources*` replace `/api/admin/sounds*`.
  - `/api/sounds/{name}` remains as an alias.
  - The package asset route falls back to Common Resources for any allowed type.
- **Validate All** warns about instruction media found in neither the package nor `Resources/`.

## Consent form

- Each External Study has an optional **Consent Form** row, between the Enabled flags and Groups / Sequences.
  - Operators upload, download and remove a PDF. The server checks that it starts with `%PDF-`, and the limit is 64 MiB.
  - The PDF is stored as `Deploy/Config/consent/<study id>.pdf`.
- Participants see it full-window in the browser's PDF viewer before the study, with **Download Consent Form** and **I Consent**.
  - Consent is asked once per participant.
  - The first consent time is stored on the assignment (`consented_utc`) and written to each result `.meta.json` as `ConsentedUtc`.
  - The server refuses to start a run for a participant who still needs to consent.
- Web Local Test keeps the PDF in browser local storage, up to about 3 MB.

## Debriefing message

- Each External Study has an optional **Debriefing Message** in Markdown, up to 64 KB.
  - **Edit** opens a full-screen editor with Preview.
  - **Upload .md** and **Download .md** load and save the text.
- When the whole sequence finishes, a scrolling panel replaces the standard completion popup. It shows the debriefing, then results (if `ShowResultsAtEnd`), then the completion code with **Copy Code**.
- A participant who reopens the launch link after finishing sees the debriefing and code again.

## Server

- `ExternalStudyConfigDto` gains `consentEnabled`, `consentFileName` (managed only by the consent endpoints), `consentFileSize` and `debriefingMarkdown`.
- `ExternalLaunchReply` gains `consentRequired`, `consentFileName`, `consentedUtc` and `debriefingMarkdown`.
- New endpoints:
  - `GET` and `POST /external/consent` (participant)
  - `POST`, `GET` and `DELETE /admin/external-studies/{id}/consent`
- SQLite columns are added automatically at startup:
  - `external_studies.consent_enabled`
  - `external_studies.consent_file_name`
  - `external_studies.debriefing_markdown`
  - `external_assignments.consented_utc`
  - `external_test_assignments.consented_utc`
- Consent Form and Debriefing Message stay editable after participants are assigned.
