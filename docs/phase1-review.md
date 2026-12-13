# Phase 1 | Review of the shared starting point

Reviewed on 13 December 2026 against the [student brief](brief/). This revision belongs on the setup branch. Preserve the original phase-1 tag and commit history.

| Criterion | Revised artifacts | Remaining evidence |
|---|---|---|
| Requirements · 10 | [Markdown](requirements.md), [PDF](requirements.pdf), [traceability](requirements-traceability.md), [decisions](requirements-decisions.md). All 28 stories have three acceptance scenarios each. Six quality measures specify targets and methods. | Record measured NFR values only after actual runs. |
| Design · 10 | [Six PlantUML sources and previews](design/README.md). [Correction register](design/diagram-review.md) describes actual defects and checks. | Reconcile the implemented mappings with the design when migrations are created. |
| Docker and CI · 5 | One repository root, API and tests on .NET 8, SQL Server, automatic first-run SQL credentials, four contract tests, build, lint, TRX, coverage artifact and an ephemeral Compose health probe on pushes. | Verify first clean clone, actual workflow run and original phase-1 tag in GitHub. These checks cannot be reconstructed from files alone. |
| Prompt log · 5 | [Seven historical entries](prompt-log.md) and three documented corrections. | The three separate DevOps reconstructions do not count unless confirmed by their authors. |

## Review before merge

1. Use the existing private repository. Verify instructor and TA access, main protection, issues, required teammate review and the original phase-1 tag. Keep history intact.
2. Compare the corrected starter against any newer team changes before copying files. Keep the original weather example outside business counts. Reconcile the old context and empty test with the corrected paths while preserving any newer changes.
3. From a clean clone, follow the root README, including its smoke check. Check the workflow on the setup branch and record the real run link. Keep deployment to the team machine for the Phase 2 pipeline.
4. Record the real rotating leads in the report. If the original hard-coded SQL password was ever in use, rotate it on the affected environment. Generating a local password does not revoke an old one.

For the documents, run `python3 scripts/check-phase1.py` from the root. This checks consistency of the artifacts only.


## Correction audit

The recorded baseline is the 60-file starter revision from 13 December. The active repository root is the directory that contains compose.yaml and this docs folder. The [correction audit](PayLink-Audit.md) includes the before/after checklist and the [traceability matrix](requirements-traceability.md) identifies owners and measurement dependencies.

The command `python3 scripts/check-phase1.py` compares document structure, priority assignments, story scenarios, decision rows and transition sets. It is a consistency check. It cannot demonstrate financial correctness, successful compilation, a green workflow or a real deployment.
