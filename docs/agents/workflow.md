# Architecture workflow

1. Use `grill-with-docs` to discuss an upcoming change. It combines `grilling` for design questions and `domain-modeling` for the glossary and ADRs. Use `wayfinder` first for a design discussion that spans several topics.
2. Before ending the discussion, compare the [glossary](../../GLOSSARY.md) and [ADRs](../adr/) with the decisions made. Use `domain-modeling` directly to document an already agreed term or decision.
3. Use `to-spec` if the change needs a written specification, then `to-tickets` if it needs separate implementation tickets. Use `implement` or `tdd` for an agreed slice and `code-review` to review the resulting change.
4. Use `improve-codebase-architecture` to review existing boundaries. It uses `codebase-design` for the design vocabulary.

## Install and update skills

AuthService keeps pinned copies in `.agents/skills` for Codex. Claude Code uses the relative link `.claude/skills`. A regular clone includes the skills, manifest, and lock file.

To update, use a separate checkout of [Agent Kit](https://github.com/KirillSachkov/agent-kit) at the reviewed commit. With Git and Python 3.11+, run the following from that checkout. Replace the project path and the full commit SHA.

```sh
python3 tools/skills.py select --project /path/to/AuthService --ref FULL_COMMIT_SHA --all --client both
python3 tools/skills.py select --project /path/to/AuthService --ref FULL_COMMIT_SHA --all --client both --apply
python3 tools/skills.py preview --project /path/to/AuthService
python3 tools/skills.py install --project /path/to/AuthService
python3 tools/skills.py check --project /path/to/AuthService
```

Commit the installed skills, provider notices, manifest, and lock together. Start a new agent session after an update.
