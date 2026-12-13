<script lang="ts">
  import { cooldownDetail, fightPercent, formatClock } from '../../breakdownUtils';
  import type { CooldownUsage } from '../../models/PlayerBreakdown';
  import { spellIconUrl } from '../../timelineUtils';

  interface Props {
    cooldowns: CooldownUsage[];
    duration: number;
  }

  let { cooldowns, duration }: Props = $props();

  /** "1:20 (Deep Breath 1:23, Tail Sweep 1:18)": each use with the mechanics that hit near it. */
  function useText(cooldown: CooldownUsage, at: number): string {
    const near = cooldown.nearbyMechanics.filter((mechanic) => mechanic.useSeconds === at);
    if (near.length === 0) return formatClock(at);
    const list = near.map((mechanic) => `${mechanic.ability} ${formatClock(mechanic.seconds)}`);
    return `${formatClock(at)} (${list.join(', ')})`;
  }
</script>

{#if cooldowns.length === 0}
  <p class="empty">No cooldowns or consumables were used.</p>
{:else}
  <ul class="cooldowns">
    {#each cooldowns as cooldown (cooldown.ability)}
      <li>
        <div class="label">
          {#if spellIconUrl(cooldown.icon)}<img src={spellIconUrl(cooldown.icon)} alt="" />{/if}
          <div>
            <strong>{cooldown.ability}</strong>
            <span class="detail">{cooldownDetail(cooldown)}</span>
          </div>
        </div>
        <div class={['track', `track-${cooldown.category.toLowerCase()}`]}>
          {#each cooldown.useSeconds as at, index (index)}
            <span
              class="use"
              style:left={`${fightPercent(at, duration)}%`}
              title={`${cooldown.ability} at ${formatClock(at)}`}
            ></span>
          {/each}
        </div>
        <span class="times">
          {cooldown.useSeconds.map((at) => useText(cooldown, at)).join(', ')}
        </span>
      </li>
    {/each}
  </ul>
  <p class="note">
    Cooldown lengths and possible uses come from the game data ported from lorrgs; spells it doesn't
    define show only when they were used. Movement abilities list the encounter's avoidable and soak
    mechanics that hit within 10 seconds of each use.
  </p>
{/if}

<style>
  .cooldowns {
    display: grid;
    gap: 12px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  li {
    display: grid;
    grid-template-columns: minmax(180px, 300px) minmax(0, 1fr);
    gap: 4px 14px;
    align-items: center;
  }

  .label {
    display: flex;
    align-items: center;
    gap: 8px;
  }

  .label div {
    display: grid;
  }

  img {
    width: 28px;
    height: 28px;
    border-radius: 5px;
  }

  .detail,
  .times,
  .note,
  .empty {
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  .times {
    grid-column: 2;
  }

  .track {
    position: relative;
    height: 22px;
    border-radius: 4px;
    background: var(--bd-panel);
  }

  .use {
    position: absolute;
    top: 3px;
    bottom: 3px;
    width: 6px;
    margin-left: -3px;
    border-radius: 3px;
    background: var(--bd-cooldown);
  }

  .track-consumable .use {
    background: var(--bd-consumable);
  }

  .track-movement .use {
    background: var(--bd-proc);
  }

  @media (max-width: 600px) {
    li {
      grid-template-columns: minmax(0, 1fr);
    }

    .times {
      grid-column: 1;
    }
  }
</style>
