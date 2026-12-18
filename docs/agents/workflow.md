# Architecture workflow

1. Use `grill-with-docs` to discuss an upcoming change. It combines `grilling` for design questions and `domain-modeling` for the glossary and ADRs. Use `wayfinder` first for a design discussion that spans several topics.
2. Before ending the discussion, compare the [glossary](../../GLOSSARY.md) and [ADRs](../adr/) with the decisions made. Use `domain-modeling` directly to document an already agreed term or decision.
3. Use `to-spec` if the change needs a written specification, then `to-tickets` if it needs separate implementation tickets. Use `implement` or `tdd` for an agreed slice and `code-review` to review the resulting change.
4. Use `improve-codebase-architecture` to review existing boundaries. It uses `codebase-design` for the design vocabulary.

Clone AuthService along with the full `my-agent-kit` submodule:

```sh
git clone --recurse-submodules https://github.com/FrMks/AuthService.git
```

For an existing checkout, run `git submodule update --init --recursive` from the AuthService root. `tools/my-agent-kit` pins a commit from the `main` branch of [my-agent-kit](https://github.com/FrMks/my-agent-kit). To adopt a newer commit, run `git submodule update --remote tools/my-agent-kit` and commit the updated submodule pointer.

On Windows, create the local discovery links once per checkout. Codex and OpenCode use `.agents/skills`. Claude Code uses `.claude/skills`.

```powershell
$skills = (Resolve-Path tools/my-agent-kit/.agents/skills).Path
New-Item -ItemType Directory -Force .agents, .claude | Out-Null
New-Item -ItemType Junction -Path .agents/skills -Target $skills
New-Item -ItemType Junction -Path .claude/skills -Target $skills
```

On Linux or macOS:

```sh
mkdir -p .agents .claude
ln -s ../tools/my-agent-kit/.agents/skills .agents/skills
ln -s ../tools/my-agent-kit/.agents/skills .claude/skills
```

Start a new agent session after setup.

AuthService already defines its tracker and domain layout. Use `setup-matt-pocock-skills` when configuring another repository or changing those choices.
