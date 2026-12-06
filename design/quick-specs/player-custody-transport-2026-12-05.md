# Quick Design Spec: Transporte de NPCs sob custódia até a prisão

**Type**: Addition

**System**: Interações do Player — custódia, transporte e captura

**GDD Reference**: `PEGA GDD/GDD.md` — “Custódia, transporte e captura de NPCs”; `PEGA GDD/MVP.md` — “Perseguição e captura”

**Date**: 2026-12-05

## Change Summary

Ampliar a ação de custódia do Player para transportar um NPC por vez, arrastando o Actor preso a um ponto baixo atrás do Player. Soltar fora da prisão mantém o NPC em custódia, sem retomar a recuperação. Soltar dentro da prisão marca o NPC como Capturado em definitivo; ele permanece visível no local.

## Motivation

A custódia já pausa a recuperação, mas não implementa transporte nem conclusão da captura. O MVP exige entrega efetiva na prisão. Esta etapa completa o fluxo do lado do Player usando os Dummies como NPCs sem GOAP.

## Scope

- Usar Dummies como alvos NonPlayer.
- Implementar apenas ações do Player.
- Não implementar GOAP, navegação autônoma ou resgate por aliado.
- Não exigir NavMesh nem agentes nesta etapa.
- Preservar visualmente os Actors capturados dentro da prisão.

## Design Delta

O GDD atual retoma o temporizador quando um NPC é solto antes da prisão. Esta spec altera essa regra: a soltura fora da prisão mantém o Actor em custódia, sem recuperação automática; uma futura ação de aliado poderá reativá-lo.

A entrega continua sendo explícita: o Player precisa usar Interagir para soltar o NPC dentro da região da prisão. Entrar na região enquanto ainda o carrega não captura o NPC. A própria interação de soltura completa a captura ao detectar o NPC dentro da região.

## Approaches Considered

### Transporte do Actor

1. **Anexar o root inteiro a um ponto de carga do Player — escolhido.** O ponto fica baixo e atrás do root de gameplay, fora do modelo animado. O `CharacterController` do NPC fica desativado enquanto ele é arrastado. Ao soltar fora da prisão, o Actor volta à hierarquia e posição de mundo anteriores.
2. **Manter o Actor na hierarquia e fazê-lo seguir o ponto por atualização contínua.** Preserva a hierarquia, mas exige sincronização contínua de posição e colisão.
3. **Arrastar com uma junta física.** Não escolhido para o Dummy atual, que usa `CharacterController`; exigiria outra composição física.

### Identificação da prisão

Usar um marcador semântico de região de prisão com volume trigger para detectar a soltura nesta etapa. A região poderá receber associação a uma área NavMesh no futuro sem depender de `NavMeshAgent` agora.

## Core Rules

1. Interagir com um Actor incapacitado inicia custódia imediatamente; o temporizador de recuperação é pausado.
2. Interagir novamente com um Actor em custódia inicia o transporte, se o Player não estiver carregando outro NPC.
3. Cada Player carrega no máximo um NPC por vez. O NPC não ocupa capacidade do inventário.
4. Durante o transporte, o Player mantém velocidade normal, não pode atacar, esquivar ou usar interações comuns. Interagir fica reservado para soltar o NPC.
5. Ao soltar fora da prisão, o NPC permanece visível e em custódia, sem retomar a recuperação ou voltar à ação. O Player poderá carregá-lo novamente.
6. Ao soltar dentro da prisão, o NPC passa a Capturado, permanece visível e não retorna ao assalto. A captura não pode ser revertida.
7. Apenas o NPC carregado e solto dentro da região é capturado; entrar carregando ou haver um NPC em custódia próximo da região não basta.
8. Uma futura ação de aliado poderá reativar um NPC deixado em custódia fora da prisão. Essa ação não faz parte desta etapa.

## State Flow

```mermaid
stateDiagram-v2
    Incapacitado --> EmCustodia: Interagir
    EmCustodia --> Arrastado: Interagir
    Arrastado --> EmCustodia: Soltar fora da prisão
    Arrastado --> Capturado: Soltar dentro da prisão
    EmCustodia --> Ativo: Resgate futuro por aliado
```

Captured é terminal. O resgate futuro vale somente para Actors deixados em custódia fora da prisão.

## Affected Systems

| Sistema | Impacto |
|---|---|
| Interação do Player | Reutilizar Interagir para iniciar transporte e, enquanto carrega, soltar sem depender de foco em outro objeto. |
| Estado do Actor | Preservar `InCustody` ao soltar fora; marcar `Captured` ao soltar dentro. |
| Movimento e colisão | Manter movimento normal do Player; desativar o `CharacterController` do Actor durante o transporte. |
| Região da prisão | Criar marcador semântico e volume trigger; aceitar associação futura com NavMesh. |
| Dummies | Usar os prefabs atuais como NPCs de prova, sem GOAP. |

## Acceptance Criteria

- [ ] O Player coloca um Dummy incapacitado em custódia e o temporizador não volta a contar.
- [ ] Um Player transporta no máximo um NPC; o Actor acompanha o ponto baixo atrás do Player.
- [ ] Enquanto carrega, o Player pode mover-se, mas não atacar, esquivar ou usar interações comuns; Interagir solta o NPC.
- [ ] Soltar fora da prisão mantém o NPC visível em custódia, sem recuperação automática.
- [ ] Entrar na região carregando não captura; soltar o NPC dentro da região o marca Capturado automaticamente.
- [ ] O NPC Capturado permanece visível na prisão e não volta ao assalto.
- [ ] O fluxo funciona sem GOAP, `NavMeshAgent` ou NavMesh assado na cena.

## GDD Update Required?

**Yes.** Atualizar `PEGA GDD/GDD.md`, seção “Custódia, transporte e captura de NPCs”.
**MVP update:** não necessário; o MVP já exige transporte e entrega efetiva na prisão.