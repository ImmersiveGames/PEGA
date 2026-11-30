# MissionProof Single-Route Activity Ownership

## Goal

Organize MissionProof so Entry, Preparation, Assault, Escape and Result are Activities of one mission Route. Entry is the startup Activity, not a temporary Route. The current repo has authoring assets for Entry, Preparation, Assault and Dispute; Escape/Result transition rules are not authored in this cut.

## Agreed structure

- `Route_MissionProof_Entry` is the only MissionProof Route. Its startup Activity is `Activity_MissionProof_Entry`.
- The Entry Route's primary scene contains the environment and POIs. Keep the current `Cenario` and `POIs` grouping and keep `Enter Relic Mission Proof` inactive for this Entry-only test.
- The existing lifecycle support scene remains loaded as an additional Route-content scene under the same mission Route. It is not a second Route. It owns `PegaMissionLifecycle` and Route Global Knowledge for durable mission facts.
- Entry Activity Content owns Player admission/bootstrap only.
- Preparation Activity Content owns Player recognition/access and Player/object interaction fixtures.
- Assault Activity Content owns NPCs, Actor Groups, NPC interaction fixtures, mission NPC ingress, and the NPC-facing Global Knowledge state.
- The Route environment and POIs stay loaded during Preparation and Assault. When Assault enters, resolve POIs by their stable Object Entry IDs and publish their then-current world positions into Assault Global Knowledge. Also update the secondary NPC Group Knowledge positions used by navigation and investigation; its four POI facts must reflect the final Preparation layout.
- Keep the Stationary NPC inactive until the Global and NPC Group snapshots have both completed successfully. Do not seed the mutable Global positions as static authoring facts.
- Keep the Route Global Knowledge state distinct from Assault's NPC-facing state: relic discovery and mission facts survive Activity transitions; NPC-facing position facts are specific to the Assault Activity and reflect the final Preparation layout.
- Keep the mission relic in Assault and preserve its stable Object Entry identity.
- No Unity object reference may cross scene boundaries. Use same-scene references or stable identity queries.
- The user's existing edits in `ProjectAuditorSettings.asset` and `Assets/Editor` are out of scope and must remain untouched.

## Future stages

The intended lifecycle has Entry, Preparation, Assault, Escape and Result Activities in this one Route. The repo currently has Entry, Preparation, Assault and Dispute assets, but no Result asset and no authored Result transition. Do not introduce a second Route or invent a Result transition while reorganizing the current compositions. Resolve how the current Dispute Activity maps to Escape when implementing that stage.

## Validation limits

- Keep the Entry trigger inactive so this test proves only Entry.
- Keep the Entry Player admission/bootstrap and its bindings.
- Validate Unity text serialization and owner references statically.
- Do not claim Unity import, build, tests or Play Mode validation.

