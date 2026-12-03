# PEGA — Intenção futura para composição de apresentação

**Data:** 2 de dezembro de 2026  
**Natureza:** nota de intenção; não é ADR, plano aprovado nem autorização para implementação.

> **Estado:** esta linha de investigação foi encerrada por não haver vantagem demonstrada em separar agora a composição visual/animação do Player ou extrair um adapter Unity reutilizável. O tema pode ser retomado se surgir uma necessidade concreta de conteúdo.

## Contexto registrado

O usuário informou que o Player atual já funciona e que a animação de Tackle foi corrigida. Os perfis de Rick e Petra selecionam prefabs visuais que mantêm juntos modelo, rig, Animator/controller e FaceController; o Presenter do PEGA responde aos sinais de movimento e Tackle no Animator composto.

A investigação local encontrou suporte para manter o núcleo `immersive.composition` genérico e usar as APIs de ocorrência do Framework, que já compartilham o Composer da ocorrência. Não foi identificado benefício imediato em criar outra autoridade de composição para o Player.

## Intenções a preservar

- Manter o part `visual` do Player agrupado enquanto modelo, rig, Animator/controller e FaceController mudarem juntos.
- Não criar um segundo Composer para um Actor gerenciado pelo Framework.
- Manter `immersive.composition` neutro: chaves, dependências, contribuições e materialização opacas, sem conceitos de Actor, Player, NPC, Animator ou áudio.
- Se houver uma necessidade futura, deixar a configuração e o combinador que traduzem conceitos do jogo para parts sob responsabilidade do PEGA.
- Não extrair agora um adapter Unity reutilizável. Reavaliar essa possibilidade somente se outro consumidor demonstrar a mesma necessidade de materialização genérica.
- Não tratar a possibilidade de adicionar parts ou um perfil de apresentação como trabalho aprovado.

## Gatilhos para retomar

Reabrir a análise somente quando algum destes casos for concreto:

1. NPCs precisarem selecionar ou substituir rig/visual e conjunto de animações independentemente.
2. Um kit de áudio ou outro conjunto de apresentação precisar ser selecionado, substituído e liberado independentemente de forma recorrente.
3. Um segundo projeto precisar reutilizar a mesma materialização Unity sem incorporar semântica de jogo ao Framework ou ao núcleo Composition.

## Perguntas para uma retomada

- Qual é a unidade de troca necessária: um prefab visual indivisível ou parts separados de visual e animação?
- Como o PEGA validará compatibilidade entre rig/Avatar e animações, e entre um kit de áudio e seus alvos?
- As parts necessárias podem continuar sendo prefabs autossuficientes na API existente do Framework? Se um materializador tipado for indispensável, avaliar uma extensão no Framework; não transferir semântica de jogo para `immersive.composition`.
- O GDD já usa “Arquétipo” para uma configuração de gameplay. Se um catálogo de apresentação surgir, decidir um nome próprio para evitar misturar esses conceitos.

## Base local consultada

- Consumer Unity: `D:\Projetos\PEGA\ProjectSettings\ProjectVersion.txt` (`6000.6.10f1`), `D:\Projetos\PEGA\Packages\manifest.json` e `D:\Projetos\PEGA\Packages\packages-lock.json`.
- Perfis, parts visuais e prefabs do Player: `D:\Projetos\PEGA\Assets\PEGA\Player\PEGA_ActorProfile_Rick.asset`, `D:\Projetos\PEGA\Assets\PEGA\Player\PEGA_ActorProfile_Petra.asset`, `D:\Projetos\PEGA\Assets\PEGA\Player\Visuals\` e `D:\Projetos\PEGA\Assets\PEGA\Presentation\Actor\PegaActorAnimationPresenter.cs`.
- Contrato genérico: `D:\Projetos\ImmersivePackages\com.immersive.composition\Documentation~\Composition-Boundary.md`.
- Integração e maturidade de Actor: `D:\Projetos\ImmersivePackages\com.immersive.framework\Documentation~\Guides\Actor-Composition-Usage.md`, `D:\Projetos\ImmersivePackages\com.immersive.framework\Documentation~\API\Public-API.md` e `D:\Projetos\ImmersivePackages\com.immersive.framework\Documentation~\Architecture\ADRs\IF-ADR-050-Actor-Occurrence-Lifecycle-Authority-and-Commit.md`.

Esta nota registra o contexto e os gatilhos acima; não altera os pacotes, assets, GDD ou ADRs.
