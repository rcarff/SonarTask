# Deploy FIXED44

1. Back up `Server/Deploy/Config` (contains `sonar.db`) and `Server/Deploy/Sounds`.
2. Move the shared sound library to its new name on the host: `mv Server/Deploy/Sounds Server/Deploy/Resources`. On Windows hosts, rename the folder.
   - The new `docker-compose.yml` mounts `./Deploy/Resources:/data/resources`.
   - For this release it also still mounts `./Deploy/Sounds:/data/sounds`. If you skip the move, the API copies any files missing from Resources out of Sounds on startup, so nothing is lost.
   - After the move, you may delete the now-empty `Deploy/Sounds` folder. Remove the `./Deploy/Sounds` line from `docker-compose.yml` in a later release.
3. Rebuild the Web player (**SONAR → Build → Web**). The client, the jslib and the Settings screens changed.
4. Rebuild and restart from `Server/`: `docker compose up -d --build`.
   - On startup the API adds the new consent and debriefing columns to the existing `sonar.db` and creates `Deploy/Config/consent/`. No manual SQL is needed.
   - Verify with `curl -k https://localhost/api/health`.
5. Desktop: rebuild with **SONAR → Build → Windows x64 / macOS**. This syncs the project `Resources/` folder into `StreamingAssets/SonarTaskSeed/CommonResources` and removes the old `SonarTaskSeed/Sounds`. On first launch an existing `Documents/SonarTask/Sounds` is moved, or merged, into `Documents/SonarTask/Resources`.
6. Optional: in Settings > External Studies, add a Consent Form PDF and/or a Debriefing Message. Check them with **Save + Generate Secure Test URL** in a private window.
7. Nothing else changes:
   - experiment packages, including `Sounds/name.wav` references to common files
   - the CSV header
   - the nginx config
   - the scene layouts. Do not rebuild them; the new controls are created at runtime.
