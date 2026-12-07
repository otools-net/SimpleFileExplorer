# Dev machine: `agents/local-machine-rules.md`

What is true of the machine an agent runs on lives in `agents/local-machine-rules.md`, **not committed**
(`.gitignore`), one per machine. This note says what goes there; the notes in the repository stay true on any machine.

- **At the start of a session**, read `agents/local-machine-rules.md`. If it is missing, create it: specs (OS, CPU,
  cores, RAM, GPU, disks and their free space), where temp files and large outputs go, the shells, the versions of
  node / .NET / Python / git / Docker, the paths of tools not on the `PATH` (ffmpeg…), what is installed but stopped
  (Docker Desktop, WSL, LocalDB) and how to use it.
- **Keep it up to date**: whenever you find something about this machine that a later run would need (a path, a
  tool's version or place, a disk short of room, a service that must be started, a command that only works here),
  add it there, dated; fix or delete what is no longer true.
- What holds on any machine (a convention, a gotcha of a tool or a shell) goes in the committed notes instead.
- In the notes, `<tmp>` means the system temp folder unless the local file says where large outputs go.

## Gotchas of any Windows machine

- PowerShell 5.1 turns native stderr into errors under `ErrorActionPreference=Stop`, and a function's native output
  becomes its return value: `Invoke-Native` in `build.ps1` handles both.
- Line endings and git noise: [line-endings.md](line-endings.md).
- Docker Desktop not running makes `docker` fail on `docker_engine`: start it, see [docker.md](docker.md).
- SQL Server LocalDB has no `sqlcmd`: query a scratch database from PowerShell with
  `System.Data.SqlClient.SqlConnection`, then drop it.
- `git worktree remove --force` on a worktree holding a directory junction (`mklink /J node_modules …` pointing at
  another checkout's `node_modules`) empties the junction's **target** (2026-12-07: a worktree's `node_modules` lost;
  `npm ci` again). Remove the junction first (`rmdir <junction>`), or copy instead of linking.
