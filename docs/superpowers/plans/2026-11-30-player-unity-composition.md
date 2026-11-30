# Composição Unity do Player PEGA — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Completar a composição Unity de Petra e Rick com prefabs visuais animáveis e colisão CharacterController, mantendo a admissão/materialização do Framework e sem scripts PEGA.

**Architecture:** Cada ActorProfile aponta seu BaseContentPart `visual` para um prefab limpo que contém o modelo FBX importado e um Animator Unity com o controller de arte já existente. `PEGA_PlayerActorRuntimeHost` mantém os componentes do Framework e recebe um CharacterController Unity na raiz.

**Tech Stack:** Unity 6000.6.10f1, Immersive Framework 1.3.0, Unity Animator/RuntimeAnimatorController, CharacterController.

**Spec:** `docs/superpowers/specs/2026-11-30-player-unity-composition-design.md`

## Global Constraints

- Trabalhar somente em `D:\Projetos\PEGA`, no branch `codex/pega-0.2.0-refrash`; não criar worktree.
- Preservar componentes oficiais do Immersive Framework usados para sessão, Actor e câmera.
- Não adicionar scripts C# PEGA, asmdefs ou presenters PEGA.
- Reutilizar os FBXs, clips e Animator Controllers Unity já versionados em `Assets/PEGA/Arts/3D Models/Characters/Player`.
- Entry não materializa Actor; Preparação projeta P1 como `LogicalActorsPrepared`.
- CharacterController inicial: height 2, radius 0.5, center `(0, 1, 0)`, slope 45, step offset 0.3, skin width 0.08, min move distance 0.001.
- Root motion desativado; não implementar locomoção nem dirigir parâmetros de animação.

## Review Focus

1. FBX já contém Animator: evitar um segundo Animator e atribuir o controller ao único Animator que usa o Avatar importado.
2. FBX sem Avatar utilizável: falhar authoring/validação com diagnóstico claro; não deixar prefab com Animator inválido.
3. Petra/Rick trocados: verificar controller e prefab do modelo correspondem ao ActorProfile correto.
4. Root motion ou escala afetam o CharacterController: validar root do host em identidade e root motion desligado.
5. Ator aparece durante Entry ou deixa de materializar na Preparação: repetir o fluxo completo para os dois perfis.

---

### Task 1: Criar visuais Unity de Petra e Rick

**Files:**
- Create: `Assets/PEGA/Player/Visuals/PEGA_PlayerVisual_Petra.prefab` e `.meta`
- Create: `Assets/PEGA/Player/Visuals/PEGA_PlayerVisual_Rick.prefab` e `.meta`
- Modify: `Assets/PEGA/Player/PEGA_ActorProfile_Petra_BaseContentParts/00_visual.asset`
- Modify: `Assets/PEGA/Player/PEGA_ActorProfile_Rick_BaseContentParts/00_visual.asset`
- Reuse: `Assets/PEGA/Arts/3D Models/Characters/Player/Petra Patrol/FBX/Female_Security_Rig.fbx` e `Assets/PEGA/Arts/3D Models/Characters/Player/Petra Patrol/Animations/Female Security Anim Controller.controller`
- Reuse: `Assets/PEGA/Arts/3D Models/Characters/Player/Rick Ronda/FBX/Male_Security_01.fbx` e `Assets/PEGA/Arts/3D Models/Characters/Player/Rick Ronda/Animations/Male_Security_Model_01_Anim_Controller.controller`

**Interfaces:**
- Consumes: os dois FBXs, Avatar importado e controllers Unity existentes.
- Produces: um prefab visual por personagem com exatamente um Animator ativo e o BaseContentPart `visual` apontando para ele.

- [x] Inspecionar cada prefab importado via Unity Editor e identificar Animator/Avatar existentes.
- [x] Criar wrappers visuais limpos, preservando o prefab FBX como filho; manter ou adicionar um único Animator no root do modelo e atribuir o controller correspondente.
- [x] Definir `applyRootMotion = false` no Animator.
- [x] Atualizar os dois BaseContentParts `visual` para os prefabs PEGA novos.
- [x] Validar por Unity CLI: referência de modelo correta, um Animator ativo, Avatar não nulo, controller correspondente e nenhum script PEGA nos wrappers.

### Task 2: Adicionar colisão Unity ao Actor Runtime Host

**Files:**
- Modify: `Assets/PEGA/Player/PEGA_PlayerActorRuntimeHost.prefab`

**Interfaces:**
- Consumes: o host atual com `PlayerActorRuntimeHost`, `PlayerActorDeclaration`, `ActorCameraSubjectAuthoring`, `VisualContentMount` e `CameraObservationAnchor`.
- Produces: o mesmo host com `CharacterController` Unity configurado pelos valores desta spec.

- [x] Adicionar um `CharacterController` Unity na raiz do host, sem colliders no visual.
- [x] Configurar altura 2, raio 0.5, centro `(0, 1, 0)`, slope 45, step offset 0.3, skin width 0.08 e min move distance 0.001.
- [x] Validar por Unity CLI que há exatamente um CharacterController no host e que os componentes Framework/mounts foram preservados.

### Task 3: Verificar composição e ciclo de vida

**Files:**
- Inspect only: assets de Player, Activity Entry/Preparation e logs Unity.
- Temporary only: ferramenta Editor local para smoke test, removida antes de concluir.

**Interfaces:**
- Consumes: prefabs e profiles das Tasks 1–2.
- Produces: evidência de import/compilação limpa e de materialização correta de cada Actor na Preparação.

- [x] Rodar Unity em batchmode com import e compilação; exigir exit code 0 e ausência de erros C#.
- [x] Rodar fluxo de Entry para Preparação para Petra e Rick; confirmar escolha persistida, sem Actor projetado em Entry e modelo/controller corretos na Preparação.
- [x] Remover ferramentas temporárias; conferir `git status` e ausência de novos scripts PEGA/asmdefs.
