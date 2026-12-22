# Workflow

The code is built in VS Code with Claude Code, one step at a time.

## Lifecycle

WikiNatin follows a light SDLC. Requirements and design are written up front; tasks are written one step at a time.

| Phase | Where it lives | When it is written |
| --- | --- | --- |
| Requirements | `features/` (one file per milestone) and [requirements.md](requirements.md) | Now, and revised when a decision changes |
| Design | `design/` | Now; detail is added in each step file |
| Build | `steps/`, one file per step | Just before each step starts, never all upfront |
| Test | "Done when" and "Tests" in each feature, run in CI | With each feature, never after |
| Release | [release.md](release.md) | At milestone 8 (v1) and every later release |
| Maintain | [release.md](release.md#maintenance) | After v1 ships |

**Change rule:** a new feature idea goes to [features/later.md](features/later.md), never into the current milestone. Nothing past milestone 8 starts before v1 ships.

**Decision rule:** a changed decision is updated in [decisions.md](decisions.md) and in every file that depends on it.

## What carries context between sessions

- `CLAUDE.md` at the repo root: how we work and the rules, read every session.
- `docs/PLAN.md`: overview and the map of all other docs.
- The one `features/` file and the `design/` files the current step needs.
- `docs/steps/`: the current step is the newest file.

## Feature format

Each feature has an ID (F-xx), a short description, **Done when** (acceptance criteria: something you can click or a passing test) and, where it matters, **Tests**. A feature is finished only when every "Done when" line is true. IDs never change, even if a feature moves.

## Step size

A step is small enough to finish in one or two sittings, and ends with something that works. If it has more than one new concept or more than about eight tasks, split it. [roadmap.md](roadmap.md) lists every planned step; the full step file is still written just before the step starts. The M9 steps are a draft until v1 ships.

**Only what's needed:** a step creates only the files, projects, packages, tables and components it uses. Anything for later is created in the step that first uses it.

A step is done only when its own tests and all earlier tests pass.

## Step file template

```markdown
# Step NN: <name>
Milestone: <number>
Features: F-xx, F-yy

## Goal
What works at the end of this step.

## Concepts to learn first

## Tasks
- [ ] 

## Tests
Each test to write: its kind (see design/testing.md) and what it proves.

## Done when
A passing test or something you can click.

## Notes
What I learned, what I'd change.
```
