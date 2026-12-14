# FIXED45: Completion URL in external-study test runs

## Problem

Test launches (secure test URLs and Web Local Test `sonar_test=1` URLs) dropped the study's Completion URL. As a result, the end of a test run:
- had no **Complete Study** button
- told the tester "You may now close this browser tab", even though a real participant would be sent back to the provider

## Fix

- The server and the Web Local Test store now include the Completion URL in test replies. The reply still marks them as test runs.
- A test run's end screen matches production: **Complete Study** plus "Press Complete Study to return to the recruitment provider."
  - It adds a **TEST MODE** line that names the URL.
  - Pressing **Complete Study** in a test run shows a notice with the URL a participant would be sent to. The page never navigates, so testers are not sent to the provider.
  - Reopening a completed test link no longer auto-redirects. It shows the same notice.
- Production launches are unchanged: **Complete Study** redirects, and a reopened completed link auto-redirects.
- A study without a Completion URL still ends with "You may now close this browser tab."
- The closing text and the button action live in one place (`ExternalStudyService.CompletionClosingLine` / `CompleteStudy`). They cover the debriefing panel, the Study Complete popup and the reload screens.

## Deploy

1. Rebuild the Web player (**SONAR → Build → Web**).
2. Rebuild and restart the API from `Server/`: `docker compose up -d --build`.
   - Until the API is rebuilt, the server still drops the URL in test replies, so secure test runs keep showing the old close-tab text.
3. Nothing else changes: the database, the CSV header, the nginx config, experiment packages and scene layouts.
