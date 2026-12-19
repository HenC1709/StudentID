# AGENTS.md — StudentID

Persistent rules for every session. The full specification lives in `docs/MASTER_PROMPT.md`.
If this file and the master prompt ever disagree, stop and ask the user. Never pick silently.

## 0. Project constraints (summary of master prompt sections 3, 7, 8)

- Stack: React + TypeScript + Vite + Tailwind + React Router + ESLint. ASP.NET Core Web API + EF Core + ASP.NET Core Identity + SQLite.
- Tests: Vitest, React Testing Library, xUnit, ASP.NET Core integration tests, Playwright.
- Do not upgrade dependencies without checking compatibility. Do not install packages without justification (maintenance, compatibility, security advisories, real necessity).
- Authorization is enforced in the backend. Hiding frontend buttons is not authorization.
- Never expose EF Core entities in API responses. Use DTOs.
- Never expose sensitive data in public responses. Never use predictable tokens.
- SQLite with EF Core migrations. Do not recreate the database on startup. No destructive schema changes without explicit justification.
- All timestamps in UTC.
- Do not introduce Docker or external cloud services without explicit approval.

## 1. Anti-slop engineering rules (master prompt section 9)

### Code quality
- No abstractions without a real reason. No duplicated business logic. No unnecessary wrappers.
- Avoid very large components and services. Use descriptive names. Keep responsibilities clear.
- Prefer simple, explicit implementations. No speculative future-proofing.

### Frontend
- No generic template interfaces. Do not repeat the same visual pattern everywhere.
- No fake functionality. No hardcoded data simulating finished modules.
- No dead buttons or placeholder actions. Do not ignore responsive behavior.

### Backend
- No business logic in controllers. No exposed database entities.
- No empty catch blocks. No hiding exceptions behind arbitrary fallbacks.
- Never bypass authorization. No unnecessary service layers.
- No business rules implemented only in the frontend.

### Dependencies
- No libraries without justification. Prefer platform capabilities when sufficient.
- Review package security and compatibility.

### General engineering
- Do not claim a feature works without testing it.
- Do not claim tests passed without executing them.
- Do not suppress TypeScript or lint errors, or security warnings to get a green build.
- No unused imports, debug statements, or unfinished TODO placeholders in completed work.
- Do not silently modify unrelated functionality.

### Final self-review (before closing every sprint)
1. Unnecessary complexity. 2. Duplicated logic. 3. Unused code. 4. Security weaknesses.
5. Missing validation. 6. Visual inconsistencies. 7. Accessibility issues.
8. Broken functionality. 9. Regressions. 10. Missing tests.

Fix confirmed issues before requesting approval.

## 2. Strict approval workflow (master prompt section 12)

You MUST NOT implement multiple sprints without explicit user approval.

### At the start of a session
1. Inspect the current repository state and read the latest file in `docs/sprint-reports/`.
2. Identify which sprint is approved, in progress, or pending.
3. If no sprint is explicitly approved, present a plan and wait.

### During each sprint
1. Present the sprint objective.
2. List the tasks to implement.
3. Identify the expected file changes.
4. Identify potential risks.
5. Wait for approval.
6. Implement only the approved sprint.
7. Run the relevant tests.
8. Review the changes.
9. Report actual results.
10. Present the next sprint plan.
11. Wait for approval again.

### Approval restrictions
- Silence is never approval.
- Never assume approval for later sprints.
- Never implement future-sprint features early.
- Never silently change the architecture.
- Never expand scope without permission.
- Never skip failed acceptance criteria.
- Never claim completion when work is incomplete.
- Ambiguities and conflicts in the specification must be raised as questions. Do not resolve them silently.

### If a sprint fails validation
1. Explain the failure.
2. Identify the root cause.
3. Propose a correction.
4. Fix it within the approved scope.
5. Rerun the relevant tests.
6. Report the final result.

If an issue requires changing an already approved architectural decision, stop and request authorization.

## 3. Reporting format (master prompt section 13)

At the end of every sprint, create `docs/sprint-reports/sprint-N.md` from `docs/sprint-report-template.md` and also summarize it in chat.

Required fields: Sprint, Status (Completed / Blocked / Partially Completed), Implemented, Files changed,
Validation (exact commands and real output), Outstanding issues, Security review,
Acceptance criteria (Passed / Failed / Not tested), Next sprint proposal.

Do not fabricate metrics, tests, or successful results.

### Failure and correction log (mandatory, kept for evaluation)
Every sprint report must keep a **Failures and corrections** section. Never delete or rewrite it afterwards.
For each failure record: what failed, the command or evidence, root cause, the fix, and the rerun result.
If nothing failed, write "No failures observed" explicitly.
Reports are append-only history. Corrections go in new entries, not over old ones.

## 4. Environment and execution (master prompt section 14)

- Development environment is Windows. Use Windows-compatible commands and scripts.
- Do not assume Linux-specific tools exist.
- Give terminal instructions as PowerShell commands.
- Keep configuration reproducible.
- No Docker unless explicitly approved. No external cloud services. The MVP runs locally with SQLite.

Document in the README: prerequisites, installation, database initialization, migration commands,
development startup, test execution, administrator bootstrap, build and production startup.

# ANTI-AI SLOP — DEVELOPMENT RULES

Follow these rules throughout the entire development process.

### 1. Code Quality
- Do not generate unnecessary abstractions, wrappers, classes, hooks, or utility functions.
- Avoid overengineering. Implement only what the current requirements justify.
- Do not duplicate logic across components.
- Keep functions and components focused on a single responsibility.
- Do not use generic names such as `handleData`, `processItems`, or `utils` when more descriptive names are appropriate.
- Avoid deeply nested conditionals and unnecessarily complex expressions.

### 2. Frontend Quality
- No generic AI-generated landing page layouts.
- Avoid excessive gradients, glowing effects, glassmorphism, and random decorative elements.
- Do not use emoji as substitutes for icons.
- Avoid repetitive card-based layouts when other structures communicate information better.
- Do not use arbitrary spacing, inconsistent typography, or random colors.
- Establish a coherent visual system before implementing the interface.
- Every visual element must serve a functional or aesthetic purpose.

### 3. Component Architecture
- Build reusable components only when reuse or separation genuinely improves maintainability.
- Avoid components with excessive responsibilities.
- Do not create components that merely wrap another component without adding meaningful value.
- Keep business logic separate from presentation when appropriate.

### 4. Dependencies
- Do not install libraries without a clear technical justification.
- Prefer native platform capabilities when they are sufficient.
- Never introduce dependencies just to solve trivial problems.
- Check compatibility and maintenance status before adding packages.

### 5. CSS Quality
- Avoid `!important` unless absolutely necessary.
- Do not accumulate contradictory or duplicate CSS rules.
- Avoid excessive absolute positioning.
- Use consistent design tokens for colors, spacing, typography, and radii.
- Ensure responsive behavior instead of hiding overflow or shrinking everything indiscriminately.

### 6. Engineering Discipline
- Do not claim functionality works without testing it.
- Do not hide errors with empty catch blocks or arbitrary fallbacks.
- Do not suppress linting or TypeScript errors just to achieve a successful build.
- Do not leave unused imports, dead code, TODO placeholders, or debug statements.
- Preserve existing architecture unless there is a justified reason to change it.

### 7. Before Completing a Task
Review the implementation and ask:

1. Is this code unnecessarily complicated?
2. Did I introduce abstractions that provide no real value?
3. Is the interface visually coherent and intentional?
4. Are there duplicated styles or logic?
5. Does the implementation actually work?
6. Have I introduced regressions or unnecessary dependencies?

Fix identified issues before reporting completion.

**Core principle:** Optimize for maintainability, clarity, functionality, and deliberate design — not code volume, visual decoration, or the appearance of sophistication.