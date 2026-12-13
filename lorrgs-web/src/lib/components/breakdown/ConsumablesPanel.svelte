<script lang="ts">
  import { formatClock } from '../../breakdownUtils';
  import type { ConsumableBreakdown } from '../../models/PlayerBreakdown';
  import { spellIconUrl } from '../../timelineUtils';

  interface Props {
    consumables: ConsumableBreakdown;
    hasCharacter: boolean;
  }

  let { consumables, hasCharacter }: Props = $props();
</script>

{#if consumables.missing.length}
  <ul class="missing" aria-label="Missing consumables">
    {#each consumables.missing as missing (missing)}
      <li>{`No ${missing.toLowerCase()} at the pull`}</li>
    {/each}
  </ul>
{/if}

<div class="columns">
  <section aria-label="At the pull">
    <h4>At the pull</h4>
    {#if consumables.prepull.length || consumables.weaponEnhancements.length}
      <ul class="items">
        {#each consumables.prepull as use (use.ability)}
          <li>
            {#if spellIconUrl(use.icon)}<img src={spellIconUrl(use.icon)} alt="" />{/if}
            <span>{use.ability}</span><small>{use.category}</small>
          </li>
        {/each}
        {#each consumables.weaponEnhancements as enhancement (enhancement.slotName)}
          <li>
            {#if spellIconUrl(enhancement.icon)}<img
                src={spellIconUrl(enhancement.icon)}
                alt=""
              />{/if}
            <span>{`Weapon enhancement on ${enhancement.slotName.toLowerCase()}`}</span>
            <small>{enhancement.name ?? `Enchant ${enhancement.enchantId}`}</small>
          </li>
        {/each}
      </ul>
    {:else}
      <p class="empty">
        {hasCharacter ? 'None found.' : 'This log has no pull information for the player.'}
      </p>
    {/if}
  </section>

  <section aria-label="During the fight">
    <h4>During the fight</h4>
    {#if consumables.inFight.length}
      <ul class="items">
        {#each consumables.inFight as use (use.ability)}
          <li>
            {#if spellIconUrl(use.icon)}<img src={spellIconUrl(use.icon)} alt="" />{/if}
            <span>{`${use.item ?? use.ability} ×${use.useSeconds.length}`}</span>
            <small>
              {[
                use.category,
                use.item ? use.ability : null,
                use.useSeconds.map(formatClock).join(', ')
              ]
                .filter(Boolean)
                .join(' · ')}
            </small>
          </li>
        {/each}
      </ul>
    {:else}
      <p class="empty">None used.</p>
    {/if}
    {#if consumables.potionsPossible !== null}
      <p class="potions">
        {`Potions: ${consumables.potionsUsed} of ${consumables.potionsPossible} possible. Potions share a 5 minute cooldown: one before the pull, then one more for each full 5 minutes after the first 25 seconds.`}
      </p>
    {/if}
  </section>
</div>

<style>
  .missing {
    margin: 0 0 16px;
    padding: 0;
    list-style: none;
    display: grid;
    gap: 6px;
  }

  .missing li {
    padding: 6px 10px;
    border-left: 3px solid var(--bd-cooldown);
    border-radius: 0 6px 6px 0;
    background: var(--bd-panel);
  }

  .columns {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 300px), 1fr));
    gap: 20px;
  }

  h4 {
    margin: 0 0 8px;
  }

  .items {
    display: grid;
    gap: 8px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .items li {
    display: grid;
    grid-template-columns: 26px minmax(0, 1fr);
    column-gap: 8px;
    align-items: center;
  }

  .items li span {
    grid-column: 2;
    font-weight: 600;
  }

  .items small {
    grid-column: 2;
    color: var(--bd-ink-soft);
  }

  img {
    grid-row: span 2;
    width: 26px;
    height: 26px;
    border-radius: 4px;
  }

  .potions {
    margin: 12px 0 0;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .empty {
    color: var(--bd-ink-soft);
  }
</style>
