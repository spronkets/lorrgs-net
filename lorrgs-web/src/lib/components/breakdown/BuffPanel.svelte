<script lang="ts">
  import { fightPercent, formatClock } from '../../breakdownUtils';
  import type { BuffCategory, BuffUptime } from '../../models/PlayerBreakdown';
  import { spellIconUrl } from '../../timelineUtils';

  interface Props {
    buffs: BuffUptime[];
    duration: number;
  }

  let { buffs, duration }: Props = $props();

  const GROUPS: { category: BuffCategory; title: string; about: string }[] = [
    { category: 'Cooldown', title: 'Your cooldowns', about: 'Buffs from abilities you cast.' },
    {
      category: 'Proc',
      title: 'Procs',
      about: 'Your buffs you did not cast: weapon, trinket, set and talent procs.'
    },
    { category: 'Consumable', title: 'Consumables', about: 'Flasks, elixirs, food and potions.' },
    {
      category: 'External',
      title: 'From others',
      about: 'Buffs other players gave you during the fight.'
    }
  ];

  const groups = $derived(
    GROUPS.map((group) => ({
      ...group,
      buffs: buffs.filter((buff) => buff.category === group.category)
    })).filter((group) => group.buffs.length > 0)
  );
</script>

{#if groups.length === 0}
  <p class="about">No buffs changed during the fight.</p>
{/if}

{#each groups as group (group.category)}
  <section aria-label={group.title}>
    <h4>{group.title}</h4>
    <p class="about">{group.about}</p>
    <ul>
      {#each group.buffs as buff (buff.spellId)}
        <li>
          <span class="label">
            {#if spellIconUrl(buff.icon)}<img src={spellIconUrl(buff.icon)} alt="" />{/if}
            <span>{buff.ability}</span>
          </span>
          <span class={['track', `track-${buff.category.toLowerCase()}`]}>
            {#each buff.windows as window, index (index)}
              <span
                class="window"
                style:left={`${fightPercent(window.start, duration)}%`}
                style:width={`${Math.max(fightPercent(window.end - window.start, duration), 0.3)}%`}
                title={`${formatClock(window.start)} to ${formatClock(window.end)}`}
              ></span>
            {/each}
          </span>
          <span class="uptime">
            <strong>{`${buff.uptimePercent.toFixed(1)}%`}</strong>{` · ${buff.applications}×`}
          </span>
        </li>
      {/each}
    </ul>
  </section>
{/each}

<style>
  section + section {
    margin-top: 22px;
  }

  h4 {
    margin: 0;
  }

  .about {
    margin: 2px 0 10px;
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }

  ul {
    display: grid;
    gap: 6px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  li {
    display: grid;
    grid-template-columns: minmax(150px, 260px) minmax(0, 1fr) 110px;
    gap: 12px;
    align-items: center;
  }

  .label {
    display: flex;
    align-items: center;
    gap: 8px;
    overflow: hidden;
    white-space: nowrap;
  }

  .label span {
    overflow: hidden;
    text-overflow: ellipsis;
  }

  img {
    width: 22px;
    height: 22px;
    border-radius: 4px;
  }

  .track {
    position: relative;
    height: 18px;
    border-radius: 4px;
    background: var(--bd-panel);
  }

  .window {
    position: absolute;
    top: 0;
    bottom: 0;
    border-radius: 3px;
    background: var(--bd-proc);
  }

  .track-cooldown .window {
    background: var(--bd-cooldown);
  }

  .track-consumable .window {
    background: var(--bd-consumable);
  }

  .track-external .window {
    background: var(--bd-external);
  }

  .uptime {
    text-align: right;
    font-variant-numeric: tabular-nums;
    color: var(--bd-ink-soft);
  }

  .uptime strong {
    color: var(--bd-ink-strong);
  }

  @media (max-width: 600px) {
    li {
      grid-template-columns: minmax(0, 1fr) 96px;
    }

    .track {
      grid-column: 1 / -1;
      grid-row: 2;
    }
  }
</style>
