<script lang="ts">
  import {
    formatAmount,
    itemQualityName,
    wowheadItemUrl,
    wowheadSpellUrl
  } from '../../breakdownUtils';
  import type { CharacterBreakdown, GearItem } from '../../models/PlayerBreakdown';
  import { spellIconUrl } from '../../timelineUtils';
  import TalentLoadout from '../talents/TalentLoadout.svelte';

  interface Props {
    character: CharacterBreakdown | null;
    edition: string;
  }

  let { character, edition }: Props = $props();

  /** Gems socketed, out of the item's sockets when they are known. */
  function gemText(item: GearItem): string {
    if (item.sockets === null || item.sockets === undefined)
      return item.gems.length ? `${item.gems.length}` : '–';
    if (!item.sockets) return '–';
    const empty = item.emptySockets ? ` · ${item.emptySockets} empty` : '';
    return `${item.gems.length} of ${item.sockets}${empty}`;
  }
</script>

{#if !character}
  <p class="empty">This log has no gear or stats for the player.</p>
{:else}
  <div class="columns">
    <section class="identity" aria-label="Race and faction">
      <h4>Race and faction</h4>
      <dl>
        <dt>Race</dt>
        <dd>{character.race ?? 'Not in this log: it shows only when a racial ability is cast'}</dd>
        <dt>Faction</dt>
        <dd>
          {#if character.faction}
            <span class={['faction-name', character.faction === 'Horde' ? 'horde' : 'alliance']}>
              {character.faction}
            </span>
          {:else}
            Unknown
          {/if}
        </dd>
      </dl>
      {#if character.racialTraits?.length}
        <ul class="racials" aria-label="Racial traits">
          {#each character.racialTraits as trait (trait.spellId)}
            <li>
              {#if spellIconUrl(trait.icon)}<img src={spellIconUrl(trait.icon)} alt="" />{/if}
              <div>
                <a href={wowheadSpellUrl(edition, trait.spellId)} target="_blank" rel="noreferrer">
                  {trait.name}
                </a>
                {#if trait.cooldown}<span class="meta">{trait.cooldown}</span>{/if}
                {#if trait.casts}<span class="used">
                    {`Used ${trait.casts} ${trait.casts === 1 ? 'time' : 'times'}`}
                  </span>{/if}
                {#if trait.description}<p>{trait.description}</p>{/if}
              </div>
            </li>
          {/each}
        </ul>
      {/if}
    </section>
    {#if character.talentSpecId && character.talentTree && Object.keys(character.talentTree).length}
      <TalentLoadout {edition} specId={character.talentSpecId} talents={character.talentTree} />
    {/if}
    <section aria-label="Gear">
      <h4>Gear · item level {character.averageItemLevel.toFixed(1)}</h4>
      <div class="scroll">
        <table>
          <thead>
            <tr>
              <th scope="col">Slot</th><th scope="col">Item</th><th scope="col">Item level</th><th
                scope="col"
              >
                Enchant
              </th><th scope="col">Gems</th>
            </tr>
          </thead>
          <tbody>
            {#each character.gear as item (item.slot)}
              <tr class={{ missing: item.missingEnchant || !!item.emptySockets }}>
                <th scope="row">{item.slotName}</th>
                <td>
                  <a
                    class={`quality-${itemQualityName(item.quality)}`}
                    href={wowheadItemUrl(edition, item)}
                    target="_blank"
                    rel="noreferrer"
                  >
                    {#if spellIconUrl(item.icon)}<img src={spellIconUrl(item.icon)} alt="" />{/if}
                    {item.name ?? `Item ${item.itemId}`}
                  </a>
                </td>
                <td>{item.itemLevel}</td>
                <td>
                  {#if item.permanentEnchant}
                    {item.permanentEnchantName ?? 'Enchanted'}
                  {:else if item.missingEnchant}
                    <strong>Missing</strong>
                  {:else}
                    –
                  {/if}
                  {#if item.temporaryEnchant}<small>
                      {` + ${item.temporaryEnchantName ?? 'temporary'}`}
                    </small>{/if}
                </td>
                <td class={{ gap: !!item.emptySockets }}>{gemText(item)}</td>
              </tr>
            {/each}
          </tbody>
        </table>
      </div>
      {#if character.emptySocketSlots?.length}
        <p class="gaps">{`Empty gem sockets: ${character.emptySocketSlots.join(', ')}.`}</p>
      {/if}
      <p class="note">
        Item and enchant names come from Wowhead. Hover an item for its Wowhead tooltip with the
        player's enchant and gems.
      </p>
    </section>

    <div class="side">
      {#if character.stats.length}
        <section aria-label="Stats">
          <h4>Stats at the pull</h4>
          <dl>
            {#each character.stats as stat (stat.name)}
              <div>
                <dt>{stat.name}</dt>
                <dd>{formatAmount(stat.value)}</dd>
              </div>
            {/each}
          </dl>
        </section>
      {/if}
      {#each [{ title: 'Talents and passives', auras: character.talents }, { title: 'Raid buffs at the pull', auras: character.raidBuffs }] as group (group.title)}
        {#if group.auras.length}
          <section aria-label={group.title}>
            <h4>{group.title}</h4>
            <ul class="chips">
              {#each group.auras as aura, index (`${aura.spellId}-${index}`)}
                <li>
                  <a href={wowheadSpellUrl(edition, aura.spellId)} target="_blank" rel="noreferrer">
                    {#if spellIconUrl(aura.icon)}<img src={spellIconUrl(aura.icon)} alt="" />{/if}
                    {aura.name}
                  </a>
                </li>
              {/each}
            </ul>
          </section>
        {/if}
      {/each}
    </div>
  </div>
{/if}

<style>
  .identity {
    grid-column: 1 / -1;
  }

  .identity dl {
    display: grid;
    grid-template-columns: max-content 1fr;
    gap: 4px 16px;
    margin: 0;
  }

  .identity dt {
    font-weight: 600;
  }

  .identity dd {
    margin: 0;
  }

  .racials {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
    gap: 10px 16px;
    margin: 12px 0 0;
    padding: 0;
    list-style: none;
  }

  .racials li {
    display: flex;
    gap: 8px;
    align-items: flex-start;
  }

  .racials img {
    width: 28px;
    height: 28px;
    border-radius: 4px;
    flex-shrink: 0;
  }

  .racials a {
    font-weight: 600;
  }

  .racials .meta,
  .racials .used {
    margin-left: 6px;
    font-size: 0.85em;
    opacity: 0.75;
  }

  .racials .used {
    opacity: 1;
    font-weight: 600;
  }

  .racials p {
    margin: 2px 0 0;
    font-size: 0.9em;
  }

  .columns {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 380px), 1fr));
    gap: 24px;
  }

  h4 {
    margin: 0 0 8px;
  }

  .scroll {
    overflow-x: auto;
  }

  table {
    width: 100%;
    border-collapse: collapse;
  }

  th,
  td {
    padding: 5px 8px;
    border-bottom: 1px solid var(--bd-line);
    text-align: left;
    white-space: nowrap;
  }

  thead th {
    font-size: 0.8rem;
    font-weight: 600;
    color: var(--bd-ink-soft);
  }

  td.gap,
  .gaps {
    color: var(--bd-cooldown);
    font-weight: 600;
  }

  tr.missing td strong {
    color: var(--bd-cooldown);
  }

  a {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    color: inherit;
    text-decoration: none;
  }

  a:hover {
    text-decoration: underline;
  }

  .quality-uncommon {
    color: var(--parse-green);
  }

  .quality-rare {
    color: var(--parse-blue);
  }

  .quality-epic {
    color: var(--parse-purple);
  }

  .quality-legendary {
    color: var(--parse-orange);
  }

  img {
    width: 22px;
    height: 22px;
    border-radius: 4px;
  }

  .side {
    display: grid;
    gap: 18px;
    align-content: start;
  }

  dl {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(130px, 1fr));
    gap: 8px;
    margin: 0;
  }

  dt {
    font-size: 0.8rem;
    color: var(--bd-ink-soft);
  }

  dd {
    margin: 0;
    font-weight: 700;
    font-variant-numeric: tabular-nums;
  }

  .chips {
    display: flex;
    flex-wrap: wrap;
    gap: 6px;
    margin: 0;
    padding: 0;
    list-style: none;
  }

  .chips li {
    padding: 3px 8px 3px 4px;
    border: 1px solid var(--bd-line);
    border-radius: 999px;
    background: var(--bd-panel);
    font-size: 0.85rem;
  }

  .chips img {
    width: 18px;
    height: 18px;
    border-radius: 50%;
  }

  .note,
  .empty {
    font-size: 0.85rem;
    color: var(--bd-ink-soft);
  }
</style>
