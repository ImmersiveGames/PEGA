# ADR-COMBAT-01 — Medidor visual da incapacitação sentada

- **Status:** Accepted
- **Data:** 2026-12-03
- **Owner:** PEGA — apresentação de Actors

## Contexto

A mecânica compartilhada de combate já controla as fases do Actor e usa CountdownTimer do Immersive Foundation para a incapacitação sentada. O jogador precisa enxergar, sobre a cabeça do Actor, quanto falta dessa fase. O mesmo recurso visual poderá servir a outros indicadores de progresso.

O recorte aprovado exibe a barra somente enquanto o Actor está sentado em Incapacitated. Ela não mede a queda/sentar nem a animação de levantar. Sua duração vem do mesmo valor configurável e da mesma contagem que liberam o Actor para a fase seguinte.

## Decisão

1. O visual será um prefab reutilizável de barra horizontal em World Space. O prefab mede 120 × 16 unidades de UI e usa escala 0,0075, resultando em aproximadamente 0,9 × 0,12 m no mundo. Sua API aceita apenas visibilidade e fração restante entre 0 e 1; ele não conhece combate, Actor, timers nem animações.
2. Um presenter específico do PEGA conecta o visual ao PegaActorCombatState. Ele mostra a barra ao entrar em Incapacitated, reduz o preenchimento usando o tempo restante do timer de incapacidade existente e a oculta ao entrar em Recovery.
3. PegaActorCombatState continua sendo a autoridade do fluxo. Expõe leitura da duração/restante e um evento para a transição para a fase sentada. O presenter não cria relógio adicional. Foundation continua contando em tempo escalado.
4. O presenter procura a cabeça pelo osso HumanBodyBones.Head em um Animator humanoide; quando o Actor não tem Animator, usa o topo do collider válido com deslocamento de 0,2 m ou uma altura de fallback configurável. Para Animator humanoide, o deslocamento configurável acima do osso Head começa em 0,6 m. A barra acompanha a cabeça e orienta sua face para a posição da câmera principal a cada LateUpdate durante a fase visível.
5. O prefab de apresentação entra como um Base Content Part independente nos perfis de Player Petra e Rick. O prefab composto herda a escala local do prefab visual (sem override de escala). Os Dummies temporários reutilizam o mesmo prefab como filho composto de seus prefabs porque hoje não têm ActorProfile nem CompositionMount. NPCs reais poderão incluir o mesmo part nos respectivos perfis quando forem compostos.
6. O Framework e o pacote Immersive Composition não serão alterados. A composição de Actor existente continua dona da montagem e do lifecycle dos Base Content Parts.

### Fronteiras

- Sem Animation Events, coroutines, async/await, pools, manager global ou um segundo timer.
- A animação continua sendo feedback; ela não inicia, pausa ou conclui o medidor.
- A composição fornece o visual; o PEGA fornece o presenter que conhece o estado de combate.
- A barra fica oculta fora da fase sentada, inclusive durante a queda e a recuperação.

### Contrato de apresentação

| Estado do Actor | Barra |
|---|---|
| Knockdown | Oculta |
| Incapacitated | Visível; cheia no início e esvaziando até zero |
| Recovery | Oculta |
| Active | Oculta |

## Alternativas consideradas

### Um timer próprio no presenter
- **Vantagem:** o componente visual poderia contar sem ler o estado de combate.
- **Desvantagem:** duplicaria o relógio e poderia divergir da recuperação real.
- **Rejeitada:** a barra precisa refletir o timer que já governa a fase.

### Medidor embutido em cada modelo visual
- **Vantagem:** referência direta à hierarquia do personagem.
- **Desvantagem:** cada troca de modelo exigiria copiar e manter a barra no prefab visual, acoplando-a à skin.
- **Rejeitada:** a barra será uma parte independente da composição; o presenter resolve a cabeça do visual atualmente montado.

### Estado dirigido por Animation Event
- **Vantagem:** associação temporal direta com o clip.
- **Desvantagem:** torna animação proprietária do lifecycle e quebra Actors sem Animator.
- **Rejeitada:** os estados e o timer do gameplay permanecem autoritativos.

## Consequências

### Positivas
- Player e Actors sem Animator apresentam a mesma fase usando o mesmo estado de combate.
- O visual pode ser reutilizado por outro presenter sem duplicar o prefab de barra.
- Trocar o visual composto não remove o part do medidor.

### Custos e riscos
- Cada Actor composto mantém um Canvas pequeno; o Canvas fica desabilitado fora da fase sentada.
- O billboard usa `Camera.main`; o prefab `PEGA_CameraOutput_Default` marca explicitamente seu Unity Camera como `MainCamera`. O ajuste para múltiplas câmeras locais/co-op fica fora deste incremento.
- Os Dummies usam aninhamento direto de prefab apenas enquanto continuarem protótipos sem perfil de composição.

## Compatibilidade de Engine e pacotes

- Unity: 6000.6.10f1.
- UI: com.unity.ugui 2.6.0, já declarado pelo projeto; barra World Space sem raycaster ou interação.
- Immersive Framework: fonte local 1.3.0; ActorProfile/Base Content Parts permanecem superfícies Experimentais existentes.
- Immersive Foundation: fonte local 0.3.0; a barra lê o CountdownTimer já usado pela mecânica.
- Immersive Composition: fonte local 0.1.1; nenhum contrato do kernel é consumido ou modificado diretamente.
- APIs Unity utilizadas: Canvas World Space, Image.fillAmount e Animator.GetBoneTransform(HumanBodyBones.Head). As referências disponíveis consultadas cobrem Unity 6.0; o projeto está em 6000.6.10f1, então importação/compilação no Editor e inspeção visual continuam critérios da implementação.

## Rastreabilidade

- GDD: incapacitação e recuperação, seção Habilidades especiais.
- MVP: UI de prova e feedback de incapacitação.
- Nota de arquitetura de ataque e incapacidade: PEGA GDD/Trabalho/notas/2026-12-03-arquitetura-de-ataque-incapacidade.md.
- Guia de composição consultado: `com.immersive.framework/Documentation~/Guides/Actor-Composition-Usage.md` no checkout local de ImmersivePackages.
- Unity RenderMode.WorldSpace: https://docs.unity3d.com/6000.0/ScriptReference/RenderMode.WorldSpace.html
- Unity Animator.GetBoneTransform: https://docs.unity3d.com/6000.0/ScriptReference/Animator.GetBoneTransform.html