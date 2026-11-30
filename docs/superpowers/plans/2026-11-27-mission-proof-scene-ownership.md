# MissionProof Single-Route Activity Ownership Plan

> **Implementation workflow:** Follow `superpowers:executing-plans`. Update these task checkboxes as work proceeds.

**Goal:** Keep the whole MissionProof lifecycle in one Route and place each object under the lifetime of the Activity that uses it.

**Architecture:** `Route_MissionProof_Entry` is the mission Route; `Activity_MissionProof_Entry` is its startup Activity. Its primary scene contains the environment and POIs. Route lifecycle components stay in a Route-owned additional content scene. Preparation and Assault content live in their Activity scenes. The current project has Entry, Preparation, Assault and Dispute Activity assets; the planned Escape and Result stages remain future Activities in this same Route and receive no invented transition behavior in this cut.

**Knowledge ownership:** Keep Route Global Knowledge for mission facts that must survive Activity changes. Keep NPC-facing POI position knowledge in Assault Activity content; capture current Route POI transforms when Assault enters, after Preparation can move them.

**Workspace:** `D:\Projetos\PEGA`, branch `codex/pega-1.2.1-organization`. Do not create or use a worktree on C:.

## Constraints

- Keep `Enter Relic Mission Proof` inactive during the Entry validation.
- Keep Player admission/bootstrap and its bindings in Entry Activity Content.
- Keep the warehouse environment and POIs loaded as Route content for the whole mission.
- Keep Player recognition and Player/object interaction fixtures in Preparation.
- Keep NPC Actor Group content, NPC interaction fixtures, ingress and NPC-facing Global Knowledge in Assault.
- Do not leave a second ActivityFlow Route asset or point the Entry trigger at one.
- Preserve existing uncommitted user changes in `ProjectAuditorSettings.asset` and `Assets/Editor`; do not modify them.
- Do not run Unity import, build, tests, Play Mode or batchmode. Use static scene/profile checks only.

## Tasks

### Task 1: Make Entry the single mission Route

**Files:**
- Modify: `Assets/PEGA/GameFlow/Proofs/MissionLifecycle/Routes/Route_MissionProof_Entry.asset`
- Modify: `Assets/PEGA/GameFlow/Proofs/MissionLifecycle/ContentProfiles/RouteContent_MissionProof_Entry.asset`
- Modify: `Assets/PEGA/Scenes/Proofs/MissionLifecycle/Routes/MissionProof_EntryRoute.unity`

- [x] Set the authored Route name/description to the whole mission, with Entry as startup Activity.
- [x] Add a Route contribution for the environment/POI root so its Object Entries are registered for this Route.
- [x] Add the Route lifecycle support scene as an additional scene of this same Route.
- [x] Preserve the Cenario/POIs hierarchy and inactive Entry request.

### Task 2: Remove the duplicate Route identity

**Files:**
- Rename: `MissionProof_ActivityFlowRoute.unity` to `MissionProof_RouteContent.unity`
- Delete: `Route_MissionProof_ActivityFlow.asset` and its meta
- Delete: `RouteContent_MissionProof_ActivityFlow.asset` and its meta
- Modify: the renamed scene and route profile

- [x] Retarget its RouteContentContribution to the single mission Route.
- [x] Keep only Route-lifetime lifecycle components and Route Global Knowledge there.
- [x] Keep the support scene as Route content, never as another Route.

### Task 3: Place Activity-specific content by lifecycle

**Files:**
- Modify: Entry, Preparation and Assault Activity scenes and their content profiles.

- [x] Keep Player admission/bootstrap in Entry.
- [x] Move Player/object recognition and Player interaction fixtures to Preparation.
- [x] Move all NPC Actor Group content, NPC fixtures and mission NPC ingress to Assault.
- [x] Move the mission relic occurrence to Assault, preserving its stable Object Entry ID and prefab/component identity.
- [x] Reassign every ActivityContentContribution to the matching Activity and remove cross-scene object references.

### Task 4: Refresh NPC Global Knowledge on Assault entry

**Files:**
- Modify: PEGA Global Knowledge state and mission content code.
- Modify: Assault Activity scene.

- [ ] Keep mission-lifetime facts in Route Global Knowledge.
- [ ] Put NPC-facing Global Knowledge under the Assault Activity.
- [x] On Assault content entry, resolve Route POIs by stable Object Entry IDs and publish current world positions to Assault Global Knowledge and the secondary NPC Group Knowledge used by navigation/investigation.
- [x] Keep the Stationary NPC inactive until both snapshots complete; report unresolved POIs and do not silently continue with stale coordinates.
- [x] Validate exact contribution and Group Profile ownership.

### Task 5: Static validation and review

- [x] Run `git diff --check` (no whitespace errors; Git reported expected CRLF conversion warnings for LF-authored files).
- [x] Statically validate each scene's unique document IDs, parent/child links, local references and SceneRoots; prefab-stripped transforms retain prefab-owned hierarchy.
- [x] Validate the Route asset/profile and all Route/Activity contribution owner GUIDs and scene paths.
- [x] Confirm one MissionProof Route asset, no active FlowRoute references, Entry request inactive, and no stage-specific objects left in Entry.
- [x] Review the diff and preserve unrelated user changes. Unity import, build, tests and Play Mode were not run.

