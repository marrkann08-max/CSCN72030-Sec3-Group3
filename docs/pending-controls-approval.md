# Approved account and repository controls

Approved and completed on 7 December 2026 after the initial automatic approval review rejection.

Administrator-only **Manage users → Update account** loads an existing username, changes role/enabled state and requires confirmation. The SQLite transaction rechecks the enabled Administrator actor, protects the last enabled Administrator, and saves the audit with the change. An audit failure rolls the change back. Existing user tables receive an Enabled column defaulting to enabled; names, roles and password hashes are preserved.

Permission checks reload account status, so revocations apply to active sessions. Sign out and in to refresh navigation after a role change. A concurrent logout cannot be overwritten by an earlier permission lookup. No real application accounts or credentials were changed during development; verification uses temporary databases. No password reset or deletion was added.

GitHub confirmed **Branch protection rule created** after verification. The saved `main` rule requires one approving review and successful GitHub Actions `build`, dismisses stale approvals, and applies to administrators. Force pushes and deletions remain disallowed. Repository visibility and collaborators were unchanged.

Source changes remain staged for the author to commit and push. Real usability sessions, the eight-hour run and final release review/rehearsal remain separate requirements.
