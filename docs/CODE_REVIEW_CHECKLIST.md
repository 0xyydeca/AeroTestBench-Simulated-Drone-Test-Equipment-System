# Code review checklist (AeroTestBench)

Use this for **PRs** and **solo self-review** before merging to `main` / `develop`. It complements [SCM_PLAN.md](SCM_PLAN.md).

---

## Correctness

- [ ] Behavior matches **REQUIREMENTS** / **TRACEABILITY** rows touched by the change.
- [ ] **UDP / TCP / JSON** contracts unchanged unless **docs + tests** were updated together.
- [ ] **Secure command** allowlists updated in **all** layers when verbs change: C# `SecureCommandAllowlist`, API `CommandEndpoints`, **`SecureFirmwareCore`**, **`AeroSecureBench.SecureFirmwareCore`**.

---

## Embedded / simulator (when applicable)

- [ ] **FSM** transitions are **thread-safe** and covered by **CommandProcessor** tests.
- [ ] **Control loop** changes keep **watchdog** `MarkIterationComplete` on every exit path that represents a finished tick (including telemetry-off delays).
- [ ] **HAL** changes keep **shared state** (`SimulatedHalState`) coherent across drivers.

---

## Tests

- [ ] `dotnet test` (Linux filter solution) passes locally.
- [ ] `make native && ./build/cmake-unix/AeroTestBench.EmbeddedCore/embedded_core_tests` when C++ embedded headers change.

---

## Documentation

- [ ] **CHANGELOG** entry for user-visible or contract changes.
- [ ] **UML** / **SDD** / **TEST_PLAN** updated when diagrams or procedures change.

---

## Security (when applicable)

- [ ] No **secrets** committed; demo keys only where already documented.
- [ ] MAC / replay / secure-boot paths remain aligned between **C#** and **`sfc_*`**.

---

## Revision

| Version | Date | Notes |
|---------|------|-------|
| 1.0 | 2026-04-30 | Initial checklist. |
