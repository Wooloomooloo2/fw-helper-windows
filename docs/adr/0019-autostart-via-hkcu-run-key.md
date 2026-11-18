# 0019 — Autostart via the per-user Run key, not a Task Scheduler logon task

- **Status:** Accepted
- **Date:** 2026-11-18
- **Supersedes:** point 3 (Autostart) of [ADR 0008](0008-g-helper-style-runtime-plumbing.md)

## Context

ADR 0008 copied G-Helper's autostart: a Task Scheduler logon task named `FwHelper`. G-Helper runs elevated, so it can create
one. FW-Helper runs unelevated (`admin=False` in every log session, ADR 0016: nothing may need admin).

On 2026-11-18 the task was found missing. Ticking "Run on startup" then failed twice with
`Can't create startup task: Access is denied. (0x80070005 (E_ACCESSDENIED))`. The user is in Administrators, but only as
deny-only under UAC (medium integrity). **Registering a task with a logon trigger needs admin**, so the old task can only have
been created from an elevated run. Unelevated, the app can't create it again.

## Decision

Autostart is a value in the per-user Run key:
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `FwHelper` = `"<exe>" -tray`.

- `-tray` starts the app hidden (it already existed; the old cwd = System32 check stays for any task that is left over).
- `Startup.StartupCheck` (at every start) re-points the value if the exe moved, and migrates an old `FwHelper` task: it sets the
  Run value and then tries to delete the task. A task created elevated may not be deletable; then both start the app at logon,
  which does no harm because the newer instance closes the older one (ADR 0008, point 4).
- The `TaskScheduler` NuGet package is kept only for that migration.

## Consequences

- No admin, no UAC prompt, no error.
- The app no longer starts at `Highest`. It doesn't need to, since nothing needs admin (ADR 0016).
- The entry shows in Settings → Apps → Startup and in Task Manager → Startup apps, where the user can switch it off. Windows records that
  in `StartupApproved\Run`, and the Run value stays, so the checkbox still shows ticked. If autostart "doesn't work", look there first.
- Run-key apps start a few seconds after Explorer, which may be later than the task did (2 s delay).
- Not yet verified at a real logon: hardware test plan, "Autostart (Run key)".
