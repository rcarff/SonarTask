# Deploy FIXED43

1. Back up `Deploy/Config` (contains `sonar.db`) as usual.
2. Rebuild the Web player (**SONAR → Build → Web**). The Settings editor and the Study Complete popup changed.
3. Rebuild and restart the API from `Server/`: `docker compose up -d --build`. On startup the API adds the new completion-code columns to the existing `sonar.db`. No manual SQL is needed, and existing studies keep working with no completion code. Verify with `curl -k https://localhost/api/health`.
4. In Settings > External Studies, set **Completion Code** on each study that needs one, and check it with **Save + Generate Secure Test URL**.
5. The CSV header, bind mounts and experiment packages are unchanged. Do not rebuild the editable scene layouts; the new controls are created at runtime.
