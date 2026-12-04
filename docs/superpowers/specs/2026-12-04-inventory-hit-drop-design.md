# Inventário: queda ao receber golpe

**Data:** 2026-12-04
**Status:** Aprovada pelo usuário para implementação.

## Intenção

Reduzir a espera da coleta de 1 segundo para 0,25 segundo e fazer o Actor perder visualmente todos os itens que já carrega quando recebe um impacto válido. Os próprios itens devem saltar e se espalhar como moedas do Sonic, continuar existindo no mundo e poder ser recolhidos de novo.

## Comportamento proposto

- PegaActorCombatState publica um evento de impacto somente quando o resultado do combate for KnockbackOnly ou Incapacitated. Ataques ignorados por proteção, indisponibilidade ou incapacidade não causam outra queda.
- PegaActorPhysicalInventory escuta esse evento no mesmo Actor. Ao recebê-lo, libera todos os itens possuídos de uma vez.
- Cada PegaObjectEntryPhysicalItem usa um Rigidbody no root. Enquanto está no inventário, seus colliders ficam desligados e o corpo fica cinemático; ao cair, os colliders e a gravidade voltam, e o corpo recebe velocidade para cima, espalhamento lateral e rotação.
- As direções laterais se distribuem ao redor do Actor para separar visualmente os itens. O item mantém sua identidade e volta a ficar disponível para seleção e coleta.
- PegaObjectEntryPickUpAction usa 0,25 segundo no default e nas duas instâncias da cena de demonstração.
- Força vertical, espalhamento horizontal e velocidade angular ficam calibráveis no Inspector, com unidades e limites. Valores iniciais propostos: 4 m/s para cima, 2,5 m/s para os lados e 720 graus/s de rotação.
- O PEGA registra um único evento de descarte por impacto com Actor, quantidade e IDs dos itens; não há logs por frame.
- O fluxo usa evento síncrono e física nativa do Unity. Não adiciona async, Task ou corrotinas.

## Abordagens consideradas

1. **Arremessar os próprios itens com Rigidbody — escolhida.** Produz o salto físico pedido, deixa os objetos no mundo e permite recolhê-los novamente. Requer Rigidbody nos itens físicos.
2. **Animar um arco sem física.** Dá uma trajetória totalmente controlada, mas os itens não colidem nem reagem ao cenário durante o voo.

## Limites

A regra vale para qualquer Actor PEGA que componha inventário físico e estado de combate. Este incremento não adiciona a composição de inventário aos NPCs nem altera o cálculo do ataque, o Framework ou as regras normativas do GDD.

## Aceite observável

No Play Mode, coletar um item leva cerca de 0,25 segundo. Depois de carregar vários itens, um impacto válido os lança para fora; o inventário fica vazio, os itens caem no cenário e podem ser selecionados e recolhidos novamente. Um ataque ignorado não dispara outro descarte.
