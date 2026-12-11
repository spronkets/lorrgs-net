const WOWHEAD_ICON_CDN = 'https://wow.zamimg.com/images/wow/icons';

function normalizeIconName(iconName: string): string {
  return iconName.replace(/^\/+/, '').replace(/\.[^.]+$/, '');
}

export function getWowheadCdnIconUrl(
  iconName: string | undefined | null,
  size: 'medium' | 'large' = 'large'
): string {
  if (!iconName) {
    return `${WOWHEAD_ICON_CDN}/${size}/inv_misc_questionmark.jpg`;
  }

  return `${WOWHEAD_ICON_CDN}/${size}/${normalizeIconName(iconName)}.jpg`;
}

export function getZoneIconUrl(iconName: string | undefined | null): string {
  return getWowheadCdnIconUrl(iconName);
}
