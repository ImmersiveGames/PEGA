# PEGA Player Object Interaction Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox syntax for tracking.

**Goal:** Implement a PEGA-owned, volumetric Player focus and a shared object-operation path that can later be called by NPC GOAP actions.

**Architecture:** Native Unity Physics gathers Object Entry candidates in a configurable 3D volume around and in front of the Actor; PEGA confirms identity, eligibility, obstruction, priority, one-target focus, and feedback. The Actor’s horizontal facing comes from its root transform, never the camera. A shared operation request and object-offer/action contract serves Player input now and leaves an explicit entry point for future NPC actions.

**Tech Stack:** Unity 6000.6.10f1, C#, Unity Physics and Input System, Immersive Framework resolved to 1.3.0. Framework Object Entry recognition is Experimental and is used only to resolve recognized occurrence identity.

**Spec:** docs/superpowers/specs/2026-12-04-pega-player-object-interaction-design.md

## Global Constraints

- GDD interaction rule: target is in front and in a valid area; the nearest compatible candidate has priority and visual feedback; phase, state, capability, physical range, and resources filter operations.
- The discovery volume is three-dimensional and includes targets above and below the Actor; each evaluation publishes exactly one focus.
- The Player camera is not a selection input; horizontal facing uses the Actor root’s current forward direction, which holds the last movement heading while idle.
- Attack remains independent: Interact never falls back to Attack.
- Recognition confirms an Object Entry occurrence; it does not discover space, determine action eligibility, or authorize an operation.
- Inspector-exposed gameplay calibration values require readable names, units, tooltips, and range validation. Useful geometry and dynamic selection need Scene View Gizmos that reflect the simulation, with editor-only diagnostics.
- Do not begin gameplay implementation before PP-37’s Stage 5 pursuit gate is accepted, unless a concrete GDD dependency is documented.
- Compare APIs with the resolved Framework package and its current official documentation. Do not treat the MVP’s older package pin as a minimum-version blocker or as permission to update the dependency.

## Review Focus

1. A valid Object Entry below or above the Actor’s eye-height remains discoverable through the volume and is not rejected by a camera or eye-line ray — validate in Task 3 and Task 6.
2. A vertical stack yields one stable focus; after the focused item is collected, the next eligible item becomes focus — validate in Tasks 4 and 6.
3. Several child colliders for one occurrence produce one logical candidate; invalid, ambiguous, or unavailable recognition never becomes an operation target — validate in Tasks 1 and 3.
4. A target that disappears, becomes reserved, changes phase/state, or leaves range between focus and execution cannot commit an Effect — validate in Tasks 2 and 6.
5. With an uncontrolled camera and no movement input, focus still follows Actor facing and Interact never invokes Attack — validate in Tasks 5 and 6.

---

### Task 0: Confirm the production gate and source compatibility

**Files:** Read only: PEGA GDD/ADR PP-37 evidence, Packages/manifest.json, packages-lock.json, resolved Framework README/CHANGELOG/API docs, current Player runtime prefab, MissionRouteContent scene, and historical interaction code at commits d5de793 and f9aeae2.

**Interfaces:** Consumes the approved design spec and current checkout at f0160f2. Produces a go/no-go for implementation and a source-to-current-API compatibility map.

- [x] Confirm PP-37 Stage 5 pursuit acceptance. The Trello #90 completion comment reports acceptance; checklist items remain incomplete and no detailed evidence attachment was available, so this remains reported rather than independently reproduced.
- [x] Compare the historical discovery, selection, recognition-access, operation, inventory, and Pick Up sources against current HEAD; record which routines are safe to adapt and which are obsolete.
- [x] Confirm current Framework 1.3.0 query/binding signatures and Experimental status from the resolved package docs. Do not restore the old ImmersiveGames.Perception dependency just to regain broad-phase discovery; this plan uses Unity Physics directly.
- [x] Confirm the current Player Actor and Route composition points before editing prefabs or scenes.

### Task 1: Restore the shared interaction request and action contracts

**Files:**
- Create: Assets/PEGA/Interactions/Runtime/Core/PEGA.Interactions.Core.asmdef
- Create: Assets/PEGA/Interactions/Runtime/Core/PEGAObjectInteractionContracts.cs
- Create: Assets/PEGA/Interactions/Runtime/Core/PEGAObjectInteractionAction.cs
- Create: Assets/PEGA/Interactions/Runtime/Core/ObjectEntry/PegaObjectEntryInteractionAggregator.cs
- Create: Assets/PEGA/Interactions/Runtime/Actor/PEGAActorObjectInteractionMechanic.cs
- Create: Assets/PEGA/Tests/EditMode/PEGA.Interactions.Editor.Tests.asmdef
- Create: Assets/PEGA/Tests/EditMode/InteractionContractTests.cs

**Interfaces:**
- Produces an explicit participant enum for Player and Npc, a validated Object Entry interaction request, an action base that owns eligibility/execution/result, and an object-root aggregator that owns authored offers.
- Request construction follows the historical contract: TryCreate(participant, actorRoot, targetRoot, occurrenceAuthority, out request, out diagnostic).
- Aggregator exposes TryGetAvailableActions(request, out actions, out diagnostic) and TryStart(action, request, out executionId, out diagnostic).
- A caller-supplied occurrence authority validates the exact current target root and ObjectEntryId. Player authority is focus/discovery-scoped; a future NPC adapter must validate against its own authorized GOAP target/knowledge. Do not derive authority from names, arbitrary Transform.root, or a Rigidbody.

- [x] Adapt the historical contract to current Framework types; preserve Actor and Object Entry identity as separate types and reject invalid/stale requests before action code runs.
- [x] Make offers explicit on the exact Object Entry root, with participant eligibility, and reject duplicate or foreign-root action composition.
- [x] Keep result, physical Effects, and information/knowledge updates as separate outputs; an operation rejection must not report success or apply success Effects.
- [ ] Write Edit Mode tests for rejecting missing Actor/occurrence authority and foreign-root offers; run them first and confirm assertion failures, not compilation errors.
- [x] Implement the contracts and aggregator in the focused core assembly, leaving Player-facing mechanics in Assembly-CSharp; rerun the same tests and confirm they pass. Final focused Edit Mode runs passed 6/6; the first red attempt failed during assembly setup, so it does not satisfy the intended assertion-level red evidence.
- [x] No NPC GOAP action is added in this task.

### Task 2: Add the bounded shared Pick Up operation

**Files:**
- Create: Assets/PEGA/Interactions/Runtime/PEGAActorPhysicalInventory.cs
- Create: Assets/PEGA/Interactions/Runtime/ObjectEntry/PEGAObjectEntryPhysicalItem.cs
- Create: Assets/PEGA/Interactions/Runtime/ObjectEntry/PegaObjectEntryPickUpAction.cs
- Modify: Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab, only if the Player’s physical inventory belongs on this prefab in the current composition.

**Interfaces:**
- Consumes Task 1’s request, action, and aggregator contracts.
- Pick Up validates the current participant, exact occurrence, range, item availability, phase/state, and inventory capacity before starting and again before committing.
- Reservations are held on both the item and destination inventory for the execution ID; only one concurrent request may transfer the item.

- [x] Adapt the historical physical-item and inventory components, keeping capacity and item availability on the actual shared state rather than in the focus source.
- [x] Implement Pick Up as the first concrete action, with the GDD’s one-second base cadence as its initial duration and Inspector calibration where authored.
- [x] Revalidate Actor, Object Entry occurrence, phase/state, range, reservation, and inventory capacity immediately before committing; release reservations on every failure or cancellation path. Added regression cases for incapacitation, range loss, and disabling the item while reserved; final execution remains pending.
- [ ] Validate the failure case from Review Focus 4: invalidation after start returns an explicit failed result and leaves inventory/item Effects unchanged.

### Task 3: Build volumetric Object Entry discovery with native Physics

**Files:**
- Create: Assets/PEGA/Player/Perception/PegaPlayerObjectEntryCandidate.cs
- Create: Assets/PEGA/Player/Perception/PegaPlayerObjectEntryDiscoverySource.cs

**Interfaces:**
- Produces Candidates as a read-only snapshot grouped by recognized Object Entry occurrence, not by collider.
- Exposes TryBindRecognitionQuery(ObjectEntryOccurrenceQueryBinding binding, out diagnostic) and UnbindRecognitionQuery(ObjectEntryOccurrenceQueryBinding binding). It reports whether a candidate remains in its latest recognized snapshot but does not become a generic operation authority.
- The source uses a CharacterController-derived physical origin and a flattened Actor.transform.forward; it never reads a camera.

- [x] Query candidates with Physics.OverlapBoxNonAlloc over an Actor-oriented box; configure forward depth, lateral half-width, vertical reach above, vertical reach below, layer mask, and trigger policy as serialized Inspector values with units, tooltips, and bounds.
- [x] Build the box center and height from the CharacterController interaction origin and asymmetric above/below spans, so below-eye and elevated objects are both inside the same 3D query.
- [x] Exclude colliders under the Player Actor; resolve each remaining collider through the bound Framework recognition query; group child colliders by the recognized occurrence identity and ObjectEntryId.
- [x] Treat Unrecognized, Invalid, Unavailable, and Ambiguous query results as non-targets; retain diagnostics for developers without changing gameplay knowledge.
- [x] Handle a saturated non-alloc query buffer explicitly by resizing/requerying or reporting incomplete acquisition; never silently drop candidates or let Physics return order decide selection.
- [ ] Validate Review Focus 1 and 3 with temporary lower, upper, and multi-collider Object Entries in Play Mode.

### Task 4: Select one eligible target and provide PEGA-owned feedback

**Files:**
- Modify: Assets/PEGA/Interactions/Runtime/Core/PEGA.Interactions.Core.asmdef
- Create: Assets/PEGA/Interactions/Runtime/Core/Selection/PegaPlayerObjectEntryCandidatePrioritizer.cs
- Modify: Assets/PEGA/Tests/EditMode/PEGA.Interactions.Editor.Tests.asmdef
- Create: Assets/PEGA/Tests/EditMode/PlayerObjectEntryPriorityTests.cs
- Create: Assets/PEGA/Selection/Player/PegaPlayerObjectEntrySelectionSource.cs
- Create: Assets/PEGA/Player/Perception/Editor/PEGAPlayerObjectEntryDiscoveryGizmos.cs
- Create: Assets/PEGA/Selection/Player/Editor/PEGAPlayerObjectEntrySelectionGizmos.cs
- Create: Assets/PEGA/Presentation/Player/PEGAPlayerSelectionFeedbackPresenter.cs
- Create or adapt: a focused Object Entry outline feedback component under Assets/PEGA/Presentation/ObjectEntry/.

**Interfaces:**
- Selection exposes one nullable CurrentSelection and SelectionChanged(old, current); no consumer can observe multiple simultaneous focuses.
- Selection consumes the Task 3 candidate snapshot and Task 1 availability contract.
- The feedback presenter subscribes to SelectionChanged and applies feedback to exactly the focused occurrence, clearing the previous occurrence on every switch or loss.

- [x] Filter candidates by active Actor state, a currently offered and executable Player action, 3D surface reach, front volume, and physical obstruction before ranking.
- [x] Measure distance from the configured CharacterController interaction origin to Collider.ClosestPoint(origin) in full 3D; do not impose a vertical-angle cutoff and do not cast from the camera or an eye-height-only point. After review, ranking uses the nearest unobstructed surface sample so a hidden nearest face cannot make a partially visible candidate outrank a nearer visible surface.
- [x] Use physical visibility rays only as obstruction checks from the Actor interaction origin to reachable candidate surface samples. Ignore Player colliders and colliders belonging to the same recognized occurrence; accept a candidate when at least one valid sample is unobstructed.
- [x] Rank by nearest valid 3D surface distance. Within a serialized 0.05 m initial tie tolerance, use horizontal alignment with Actor.transform.forward, then the Framework occurrence identity as a stable tie-break. Retain the existing focus only inside this same close-tie band; never use Physics enumeration order or weighted scoring that can make a farther candidate win outright.
- [x] Add Edit Mode cases for nearest-first outside the tie band, horizontal-facing tie-break, retained-focus stability inside the band, and stable-identity exact ties; verify each fails before the prioritizer exists and passes after integration. Final Edit Mode priority/contracts run passed 6/6; the first red attempt failed during assembly setup, not on assertions.
- [x] Do not add target cycling in this increment. A focused item becoming unavailable must disappear and let the next candidate surface. If Play Mode shows that an intended stacked target cannot be selected by operating the nearer target or repositioning, stop and request a separate control/GDD decision before adding an input. The live stack behavior remains unverified.
- [x] Draw the configured discovery and selection geometry in Edit and Play Mode, and dynamic candidate/focus details only when they exist. Keep debug code editor-only; Gizmos must read the same parameters/results as gameplay.
- [ ] Validate Review Focus 2: two stacked interactables show one outline at a time, and removing/collecting the current one transfers focus to the next eligible occurrence.

### Task 5: Route Player Interact input to the focused operation

**Files:**
- Modify: Assets/PEGA/Player/PEGA_PlayerInputActions.inputactions
- Regenerate through Unity import: Assets/PEGA/Player/PEGA_PlayerInputActions.cs
- Create: Assets/PEGA/Interactions/Runtime/Player/PEGAPlayerObjectEntryInteractionIntentSource.cs
- Create: Assets/PEGA/Interactions/Runtime/Player/PEGAPlayerObjectEntryInteractionOccurrenceAuthority.cs
- Modify: Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab

**Interfaces:**
- Consumes PlayerGameplayInputReader, the authored Interact InputActionReference, Task 4’s current focus, and Task 1’s action list/start methods.
- The Player occurrence authority validates that the focused target still resolves to the same Framework occurrence in the discovery snapshot. Future NPC authority is a separate GOAP/knowledge adapter.
- A press with one available action starts it; zero available actions does nothing; multiple available actions are exposed as a typed action-choice request for the contextual menu layer. Rendering a multi-action menu is outside this first one-action Pick Up slice and must not be replaced by arbitrary action ordering.

- [x] Add the Interact Button action to the existing gameplay map and bind the approved GDD B control; do not invent a keyboard binding that the GDD does not define.
- [x] Regenerate the Input System C# wrapper through Unity; do not hand-edit generated code.
- [x] On the press edge, request the selected occurrence’s current available actions and submit only a still-valid choice. Never route an empty/invalid interaction to Attack.
- [x] Preserve the action list for later quick-menu UI, without adding unapproved menu layout or pausing gameplay.
- [ ] Validate Review Focus 5 in Play Mode with the camera uncontrolled, Actor idle after a movement heading, and Attack available on its independent action.

### Task 6: Compose Route access and perform acceptance review

**Files:**
- Create: Assets/PEGA/GameFlow/Mission/PegaMissionPlayerObjectEntryRecognitionAccess.cs
- Modify: Assets/PEGA/GameFlow/Mission/Scenes/Route/MissionRouteContent.unity
- Modify: Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab
- Author one bounded Object Entry item composition in the existing mission content for the first Pick Up slice; do not modify GDD, MVP, ADR, TASKS, Trello, GitHub, or GanttFlow.

**Interfaces:**
- Route access owns the Route-scoped ObjectEntryOccurrenceQueryBinding and current Player Actor reference, binds the query to the current Player discovery source on Route entry/reference changes, and unbinds on Route exit.
- The Object Entry composition contains the Framework declaration, physical item, interaction aggregator, and Pick Up action on the exact recognized root.

- [x] Implement the access binder using the current PegaMissionPlayerAttackRecognitionAccess RouteContentBehaviour lifecycle pattern; reject missing or mismatched Route bindings and detach on exit.
- [x] Author the Object Entry query binding on MissionRouteContent and connect it through the official Player slot reference; do not let the Player prefab own mission-scoped recognition authority.
- [x] Compose one interactable item with a single Player Pick Up offer and place a second instance above/below it for the vertical-stack acceptance scenario.
- [x] Run Unity CLI batch import/compile with the configured Unity 6000.6.10f1 Editor, recording static/import/compile results separately from observed Editor Play Mode results. Do not create a build. The original checkout remained locked, so final compilation was completed in an isolated copy containing the current Assets/Packages/ProjectSettings and resolved package cache; PEGA runtime and test assemblies compiled with no C# errors.
- [ ] In Play Mode validate: lower and upper targets; one focus through a stack; next target after collection; several colliders mapping to one occurrence; obstruction; stale/occupied target rejection; camera independence; no Interact-to-Attack fallback.
- [x] Recheck the changed file list against the task scope and report separately what static inspection proved and what was observed in Unity.

## Self-Review

- **Spec coverage:** volume and vertical reach are Task 3; nearest-first priority, singular focus, stack behavior, obstruction, Gizmos, and feedback are Task 4; shared Player/NPC-capable operation contracts and first operation are Tasks 1–2; input and no attack fallback are Task 5; Route recognition and runtime proof are Task 6; PP-37 and current package compatibility are Task 0.
- **Step scan:** every implementation action names one component or one verifiable integration; no step authorizes broad restoration of historical Perception or a GOAP rewrite.
- **Type consistency:** request and aggregator signatures are established in Task 1 and consumed by Tasks 2, 4, and 5; candidate snapshot and query binding are established in Task 3 and consumed by Tasks 4–6; Player authority stays separate from the future NPC knowledge adapter.
- **Review Focus:** all five failure classes map to explicit Play Mode acceptance scenarios owned by their implementing tasks.
- **Proportion:** this plan limits the first increment to one physical Object Entry action and shared contracts; multi-action menu presentation, Actor-target interactions, placements without POIs, NPC GOAP adapters, and cooperative contention policy remain follow-up work.

## Deferred follow-up

After this slice and its acceptance evidence, add operation-specific offers for POIs and valid placement locations; define the contextual multi-action UI; add Actor-occurrence interactions such as carrying/incapacitated Actors; and let NPC GOAP Actions call the shared executor with GOAP-authorized known targets. NPCs must never read Player focus or inherit its unfiltered physical discovery candidates as knowledge.
