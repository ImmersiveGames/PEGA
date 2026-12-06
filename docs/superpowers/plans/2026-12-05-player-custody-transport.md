# Player Custody Transport and Prison Delivery Implementation Plan

> For agentic workers: REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan.

**Goal:** Let the Player take one incapacitated Dummy into custody, drag it behind the Player, release it anywhere, and permanently capture it only when Interact releases it inside the prison region.

**Architecture:** Keep custody and capture authoritative in the Actor lifecycle. Add a Player-owned transport coordinator with one low, rear carry anchor. Starting transport remains a normal Object Entry action on the selected NPC. While carrying, Interact is handled by the coordinator before target selection, so it releases the NPC without requiring focus. A semantic prison region backed by a trigger volume answers the release-time location check; entering it while carrying has no state effect. The entire flow is synchronous.

**Tech Stack:** Unity C#, Input System, existing PEGA Object Entry interactions, CharacterController, Unity CLI for asset authoring and compilation.

**Approved design source:** [PEGA GDD — Custódia, transporte e captura de NPCs](../../../PEGA%20GDD/GDD.md)

## Global Constraints

- Work only in the real project at D:\Projetos\PEGA, on branch codex/pega-player-npc-custody.
- Preserve the user's current changes to Packages/packages-lock.json and the untracked Assets/InitTestScened83f460f-5565-48b1-b688-5726f5666680.unity files.
- Author Unity prefabs and scenes through the Unity CLI workflow; do not edit them through an open Editor.
- Scope this increment to Player actions and the existing Dummy NPCs. Do not add GOAP, NPC autonomous behavior, NavMesh requirements, or ally rescue.
- Keep timer recovery paused after custody. Captured is terminal and remains visible in the prison.
- Do not introduce async work, coroutines, or delayed state transitions for custody, transport, release, or capture.
- Use the PEGA logger for transition and rejection diagnostics; do not add direct Debug logging.
- Do not add or run automated tests in this plan. Compile/import with Unity CLI and perform the acceptance checks in the existing gameplay workflow.

## Review Focus

- Does Interact release the carried NPC even when no Object Entry is selected?
- Can a Player carry at most one NPC, and can another Player not take the same NPC while it is already being carried?
- Are the target's parent, world transform, and CharacterController state restored correctly after release?
- Is capture decided from the released NPC's position inside the marked prison volume, never merely from Player entry into that volume?
- Does custody stay paused outside the prison, and does capture remain terminal and visible inside it?
- Are normal interactions and attacks blocked while carrying while normal Player movement continues?
- Are all steps synchronous and all gameplay diagnostics routed through the PEGA logger?

---

## Task 1: Make Actor custody, transport, and capture transitions explicit

**Files:**
- Modify Assets/PEGA/Actors/Runtime/PegaActorParticipationState.cs
- Modify Assets/PEGA/Actors/Runtime/PegaActorCombatState.cs
- Modify Assets/PEGA/Prototypes/CombatDummies/Runtime/PegaCombatDummyIncapacitationFeedback.cs

**Interfaces**
- Consumes: existing custody transition and paused incapacitation timer in PegaActorCombatState.
- Produces: an explicit carried flag and guarded begin-transport, end-transport, and complete-capture transitions for the Player transport coordinator.

**Steps**
1. Extend participation state so an Actor can remain in custody while separately marked as being carried.
2. Permit transport to start only for a declared non-player Actor already in custody and not captured or carried by another Player.
3. Permit release to clear only the carried flag; keep the Actor in custody and leave the recovery timer paused.
4. Make capture a one-way transition from custody. Clear custody/transport flags, set captured, and keep the Actor non-participating. Do not add a second recovery or combat timer.
5. Expose these transitions through PegaActorCombatState so timer ownership and lifecycle checks stay in one API. Keep its combat phase at InCustody; capture is represented by the terminal participation state.
6. Emit an immediate capture-completed event for presentation and log the Actor root and resulting state.

**Verification:** Review transition guards and confirm no path from custody or captured calls recovery. Compile/import through Unity CLI after the source changes.

## Task 2: Add a semantic prison region with a release-time containment query

**Files:**
- Add Assets/PEGA/Gameplay/Runtime/PegaPrisonRegion.cs
- Unity-generated meta for the new script, if required by the project

**Interfaces**
- Consumes: a BoxCollider trigger authored as the prison's physical volume.
- Produces: a semantic component that identifies prison regions and reports whether a supplied world position is inside the volume.

**Steps**
1. Add a small region component that requires or validates a trigger collider and exposes a point-containment query for release-time checks.
2. Reject invalid/missing collider configuration with a PEGA logger diagnostic.
3. Keep the component independent of NavMesh, NavMeshAgent, and NPC collider callbacks. The carried NPC's CharacterController will be disabled, so containment must still work from its world position.
4. Do not capture on trigger entry; only the Player transport coordinator calls the containment query when Interact releases the NPC.
5. Leave room for a future NavMesh association without adding that dependency now.

**Verification:** Confirm the point query returns true for points inside the authored trigger and false outside it, including when the NPC collider is disabled.

## Task 3: Add the Player-owned transport coordinator and carry anchor

**Files:**
- Add Assets/PEGA/Interactions/Runtime/Player/PegaPlayerCustodyTransportMechanic.cs
- Modify Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab

**Interfaces**
- Consumes: the Player root, its dedicated carry anchor, Actor lifecycle transitions, the target CharacterController, and prison-region containment.
- Produces: IsCarrying, TryBeginTransport, and TryRelease operations for the input source and Object Entry action.

**Steps**
1. Add a dedicated CustodyCarryAnchor child to the Player gameplay root, outside VisualContentMount. Author it low and behind the root so the NPC is dragged, not attached to the animated model.
2. Add one coordinator to the Player prefab. It owns a single carried Actor and prevents a second target from being acquired until release.
3. On begin, validate the target's custody state, store its prior parent, world transform, and CharacterController enabled state, mark it carried, disable its CharacterController, and parent its root to the anchor while preserving the intended drag offset.
4. On release, detach the Actor, preserve its current world position, restore its previous hierarchy and CharacterController setting, and clear the Player's carried reference exactly once.
5. Query prison-region containment at the released Actor's position. If inside, complete capture; if outside, leave it visible and in custody so it can be picked up again.
6. Handle Player disable/destruction without leaving the target stuck under the carry anchor. Do not undo a completed capture.
7. Log transport start, release outcome, capture, and rejected transitions with actor and region identity.

**Verification:** Confirm there is one carrier slot per Player, a second Player cannot carry an already-carried NPC, and release restores the target's prior collision and hierarchy state.

## Task 4: Offer transport as the second interaction on a Dummy in custody

**Files:**
- Add Assets/PEGA/Interactions/Runtime/ObjectEntry/PegaObjectEntryStartCustodyTransportAction.cs
- Modify Assets/PEGA/Interactions/Runtime/Core/PEGAObjectInteractionAction.cs
- Modify Assets/PEGA/Prototypes/CombatDummies/DUMMY_Target_PlayerTackle_TEMP.prefab

**Interfaces**
- Consumes: the existing Object Entry request, the Player transport coordinator, and the target's custody state.
- Produces: an immediate Player-only Object Entry action for starting transport.

**Steps**
1. Implement an action that is executable only for a Player interacting with a different declared NonPlayer Actor that is in custody and not captured.
2. Require that the requesting Player has an available carrier slot.
3. Start transport through the Player coordinator; return a clear diagnostic if the target or carrier state changed before execution.
4. Add the action to the Dummy's Object Entry aggregator so the existing first interaction still enters custody and the next interaction starts transport.
5. Keep the existing custody action restricted to the incapacitated phase; do not make captured NPCs interactable again.

**Verification:** In the interaction flow, incapacitated offers custody, custody offers transport, and captured offers neither action.

## Task 5: Give Interact priority to release and block other Player actions while carrying

**Files:**
- Modify Assets/PEGA/Interactions/Runtime/Player/PEGAPlayerObjectEntryInteractionIntentSource.cs
- Modify Assets/PEGA/Attacks/Runtime/Player/PegaPlayerAttackIntentSource.cs

**Interfaces**
- Consumes: the transport coordinator state and current Interact/Attack inputs.
- Produces: release-first Interact routing and an attack-intent gate while carrying.

**Steps**
1. At the start of the Interact press handling, check whether the Player is carrying. If so, cancel any pending action choice, release through the coordinator, and return without consulting target selection.
2. When not carrying, preserve the current focus and Object Entry action flow.
3. While carrying, suppress the normal Object Entry action request so nearby targets/items cannot be used with the same button.
4. Prevent the Player attack source from producing an attack intent while carrying. Keep the Player movement source unchanged so normal speed and movement continue.
5. There is no separate Dodge input action in the current Player input map. Keep this increment compatible with that constraint; if a Dodge action is introduced before implementation, apply the same carrying gate.
6. Ensure inventory interactions remain unavailable while carrying through the blocked normal Object Entry route; do not alter inventory contents or the existing attack-drop behavior.

**Verification:** Check that Interact releases with no current selection, and that neither an attack nor a normal Object Entry action starts while carrying.

## Task 6: Author the Dummy setup and prison volume with Unity CLI

**Files:**
- Modify Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab
- Modify Assets/PEGA/Prototypes/CombatDummies/DUMMY_Target_PlayerTackle_TEMP.prefab
- Modify Assets/PEGA/GameFlow/Mission/Scenes/Activities/Activity_AssaultContent.unity

**Interfaces**
- Consumes: the scripts and serialized fields from Tasks 1–5.
- Produces: a playable assault scene with a Player carry anchor, interactable Dummy targets, and one marked prison trigger volume.

**Steps**
1. Use the project's Unity CLI workflow to import the scripts and author the Player prefab anchor/coordinator references.
2. Author the transport action on the Dummy prefab and confirm its Object Entry aggregator offers it to Players.
3. Add one BoxCollider trigger and PegaPrisonRegion marker to the tracked assault content scene. Size and place it as the temporary prison area.
4. Keep the separate untracked InitTestScene files untouched.
5. Confirm the scene requires no baked NavMesh and no NavMeshAgent.

**Verification:** Reopen/import the authored assets through Unity CLI and confirm there are no missing script references or invalid serialized component links.

## Task 7: Compile and walk the approved acceptance flow

**Files:**
- No additional test files are planned.
- If implementation reveals a necessary runtime fix, update only the relevant files above and keep its scope inside the approved spec.

**Steps**
1. Compile/import the Unity project through the Unity CLI and review Unity/compiler output for errors.
2. Walk the existing gameplay flow with the Dummy targets:
   - Incapacitate a Dummy and interact after it reaches the seated incapacitated phase; confirm custody begins and its recovery countdown stays paused.
   - Interact again to drag it at the low rear anchor; move at normal speed and confirm attack and other Interact actions are unavailable.
   - Release outside the prison; confirm it remains visible, in custody, and available for the Player to carry again.
   - Carry it through the prison boundary without releasing; confirm it is not captured.
   - Release inside the prison; confirm it stays visible and permanently captured, with no further custody/transport interaction.
   - Try to carry a second Dummy while the first is carried; confirm the one-NPC limit.
3. Confirm there is no NavMesh, GOAP, asynchronous work, or delayed callback required by the flow.
4. Preserve all unrelated user changes and leave the resulting work reviewable before any commit.

**Completion evidence:** Unity CLI compile/import output and a concise record of the acceptance-flow outcomes.
