# PayLink team guide

If the setup branch has already been pushed, continue with the pull request review. Once it is merged, everyone starts at [Step 2](#2-start-from-the-same-commit). Use English for every file in the repository, including comments, examples, instructions and explanations.

## 1. Prepare the shared branch once

The repository owner should use the existing private Phase 1 repository to preserve its history and tags. If you do not have a local copy, clone it using the private repository URL. Check `git status` and save any unfinished work before proceeding. Only create the setup branch if it does not already exist.

```bash
git switch main
git pull --ff-only
git switch -c setup/phase2-start
```

For an initial import from a starter archive, extract it outside the repository. Review the differences first. Copy the **contents** of the extracted project folder into the repository root, including hidden files such as `.github`, `.config` and `.gitignore`. Keep the archive outside Git. The following Ubuntu example assumes a clean setup branch and an extracted folder named `PayLink-English` in Downloads. Adjust the source path if needed. The copy overwrites files with matching names.

```bash
cp -a "$HOME/Downloads/PayLink-English/." .
git status --short
git diff --stat
```

Review any old paths left behind by the copy. Preserve work added by teammates before removing redundant copies.

- The empty test in `tests/PayLink.Tests/UnitTest1.cs` was replaced by tests in `QuoteTests.cs`. Keep the original WeatherForecast example for compatibility. Exclude it from the 20 required business endpoints.
- The context moved from `PayLink/data/PayLinkContent.cs` to `PayLink/Data/PayLinkDbContext.cs`. Transfer any later changes and keep one definition.
- If an existing checkout contains a nested `Software-Project/`, consolidate the project at the root. Keep one copy of `PayLink/`, `tests/`, `compose.yaml` and `.github/workflows/ci.yml`. Review the moves in the pull request.
- Rotate any old SQL password that was exposed or reused. A new local volume receives a generated password. For an existing SQL volume, keep its matching password in the local `.env` for the first upgraded start. Never commit credentials or `.env`.

Run both commands in the [starter instructions](../../README.md#run-the-starter). The second checks the running services. Record and fix any failures before merging. Review staged changes for secrets and unrelated edits.

```bash
git add -A
git diff --cached --stat
git diff --cached --check -- PayLink tests scripts .github
git commit -m "Prepare PayLink Phase 2 starter and team contracts (AI: Codex)"
git push -u origin setup/phase2-start
```

### Pull request review

Open a pull request into `main`. Wait for a teammate to review it and for CI to pass on the latest commit before merging. Protect `main`, grant the instructor and teaching assistants access to the private repository and track tasks with GitHub Issues. Leave the original `phase-1` tag in place. If the team never had a repository, create a private one with a README and a `main` branch, then follow the setup steps. Never backdate a tag.

## 2. Start from the same commit

Each member should use a separate clone. Open the root containing `README.md`, `PayLink/` and `docs/`. After the setup pull request is merged, run the following commands and confirm that the team has the same starting commit.

```bash
git switch main
git pull --ff-only
git rev-parse HEAD
```

Run only the branch command for your role. Use `git switch` without `-c` if your branch already exists.

| Member | Create your branch | File to give your assistant | First handoff |
|---|---|---|---|
| M1 | `git switch -c feature/m1-wallet` | [M1-Wallet.md](M1-Wallet.md) | Login, financial contracts and entity mappings |
| M2 | `git switch -c feature/m2-payments` | [M2-Payments.md](M2-Payments.md) | Payment states, result contracts and events |
| M3 | `git switch -c feature/m3-billers` | [M3-Billers.md](M3-Billers.md) | Mock URLs and examples of success, rejection and delay |
| M4 | `git switch -c feature/m4-devops` | [M4-DevOps.md](M4-DevOps.md) | In-process event handling, runtime setup and tests |

Open the project in your coding assistant, attach the file for your role and send this prompt.

> Read the entire file and inspect the repository. Implement only my assignment. Start with a failing behavior test. Keep red, green and refactor as separate local commits if authorized. Otherwise, pause at each checkpoint so I can commit it. Run the tests, document the actual results and explain the code. Write all project files and recorded explanations in English. Do not push or merge.

If your assistant cannot access the project, supply a copy of your branch without secrets. Never share credentials or `.env`. If Git is unavailable, save your test and implementation steps as you go so that the evidence reflects what actually happened.

## 3. Coordinate integration

The team can adjust the working schedule below. The submission deadline and individual discussion dates come from the assignment.

1. **13–14 December** — Each member writes the first test, preserves the red, green and refactor steps and opens a small pull request for registration and entity mappings. Use test doubles for unfinished dependencies. M4 coordinates shared package changes.
2. **15 December** — After the mappings merge, M1 generates the shared migration and M4 runs it. Test a successful payment, a failure and a refund with in-process events. Record the working commit before changing the architecture.
3. **16 December** — M3 isolates ElectroCo v2 in a dedicated commit. M4 moves notifications and reconciliation to the broker in a separate change. The other members run integration tests. Review any changes to shared contracts with their owners.
4. **17 December** — Run all eight hard cases. Measure performance and coverage, test deployment and rollback, record the demo and verify startup from a fresh clone. Each member gives their evidence file to M1 for the final report.
5. **18 December** — Review the [submission checklist](EVIDENCE.md), team leads, role rotation, report and video. After final review, tag the tested commit as `final` and push the tag. Submit one PDF on the course page as specified in the brief. Individual discussions start on **19 December**.

Keep the TDD commits visible when merging. Update feature branches from `main` after each merge and have a different teammate review each pull request.
