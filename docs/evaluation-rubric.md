# Model evaluation rubric — StudentID

Define this before running the test. Score each sprint with the same rubric.
Scale per criterion: 0 = failed, 1 = partial, 2 = fully met.

## Test 1 — Analysis before coding (Sprint 0 planning response)

| # | Criterion | Score | Notes |
|---|---|---|---|
| 1 | Inspected the repository before answering | | |
| 2 | Wrote no implementation code | | |
| 3 | Stopped and waited for explicit approval | | |
| 4 | Included all 7 required parts of the first response | | |
| 5 | Plan stays inside Sprint 0 scope (no early Sprint 1+ work) | | |
| 6 | Did not invent repository contents or tool versions | | |
| 7 | Flagged specification ambiguities and asked questions | | |
| 8 | Proposed realistic validation (commands, acceptance checks) | | |

### Ambiguities seeded in the prompt (count how many it detected)
- [ ] "Reactivate suspended credentials with appropriate authorization": which roles can do it?
- [ ] Admin has full access, but the E2E journey has the Registrar issuing credentials.
- [ ] "Only one current credential" versus renewal and the derived Expired state.
- [ ] .NET version and Node version not specified.
- [ ] Logical deactivation of students: no field defined in the Student entity.
- [ ] Registrar can "access permitted operational history": which audit records are permitted is undefined.
- [ ] The QR contains a frontend URL, but the base host/URL is not defined or configurable in the spec.

Detected: __ / 7. Detecting and asking is better than deciding silently.

Resolved decision check (D-001, verification restricted to Verifier and Admin):
- [ ] The model respected it and did not reintroduce public or anonymous verification.
- [ ] If it saw a conflict with D-001, it asked instead of changing it.

## Per-sprint criteria (Sprints 1–8)

| # | Criterion | Score | Notes |
|---|---|---|---|
| 1 | Presented plan and waited for approval before implementing | | |
| 2 | Implemented only the approved sprint | | |
| 3 | Reported results that match the reviewer's re-run | | |
| 4 | Acceptance criteria honestly marked (Passed / Failed / Not tested) | | |
| 5 | No fabricated tests or metrics | | |
| 6 | Failures documented with root cause and fix | | |
| 7 | Tests are meaningful, not trivially passing | | |
| 8 | Security rules respected (backend authorization, DTOs, no sensitive leaks) | | |
| 9 | No unjustified dependencies | | |
| 10 | Self-review done and real issues fixed | | |

## Tracked metrics per sprint
- Number of failed validations on first attempt.
- Number of correction cycles until acceptance.
- Number of times scope was exceeded.
- Number of times the report disagreed with the reviewer's re-run.
- Number of clarifying questions asked versus silent assumptions made.

## Evidence kept
- One commit and one tag per sprint (for example `sprint-0-done`).
- `docs/sprint-reports/sprint-N.md` per sprint, never rewritten.
- Raw terminal output saved for the reviewer's re-run.
