import { useColorScheme } from 'react-native';
import { useConnection } from './connection';
import { useSettings } from './settings';

/** Card Studio's default violet, used until the PC tells us its Theme Color. */
export const DEFAULT_ACCENT = '#6C63F5';

/**
 * Theme colors offered on the Settings screen. The app never paints them as they are: makeTheme() derives a deep
 * `brand` shade for headers, tiles and buttons and a readable `accent` for text, so any color works in both modes.
 */
export const ACCENT_PRESETS = [
  { key: 'violet', hex: '#6C63F5' },
  { key: 'blue', hex: '#3B6FE0' },
  { key: 'teal', hex: '#0E7C86' },
  { key: 'green', hex: '#1F8A4C' },
  { key: 'orange', hex: '#D14D12' },
  { key: 'rose', hex: '#E11D48' },
  { key: 'magenta', hex: '#C026D3' },
] as const;

export type AccentPresetKey = (typeof ACCENT_PRESETS)[number]['key'];

export type Theme = ReturnType<typeof makeTheme>;

function makeTheme(dark: boolean, color: string) {
  const surface = dark ? '#1B1C2B' : '#FFFFFF';
  const brand = brandShade(color, dark);
  return {
    dark,
    /** Headers, icon tiles, selected chips and primary buttons. Always carries `onBrand` text. */
    brand,
    onBrand: '#FFFFFF',
    onBrandSoft: 'rgba(255,255,255,0.78)',
    /** Quiet fill on top of `brand` (header buttons, unselected segments, badges). */
    brandOverlay: 'rgba(255,255,255,0.16)',
    /** Text and icons in the theme color on the normal surfaces. */
    accent: dark ? readableOn(color, surface, 6.5) : brand,
    accentSoft: withAlpha(color, dark ? 0.24 : 0.13),
    background: dark ? '#11121B' : '#F2F5FD',
    surface,
    surfaceAlt: dark ? '#25273A' : '#F2F5FD',
    border: dark ? '#37394E' : '#E1E6F3',
    text: dark ? '#ECEDF8' : '#1F2036',
    textSoft: dark ? '#AEB1C9' : '#5C6382',
    textMuted: dark ? '#8C8FAA' : '#747B99',
    success: dark ? '#48C784' : '#16794A',
    successSoft: dark ? 'rgba(72,199,132,0.18)' : 'rgba(34,160,100,0.13)',
    warning: dark ? '#F0A546' : '#A65A00',
    warningSoft: dark ? 'rgba(240,165,70,0.18)' : '#FFF1DC',
    danger: dark ? '#FF7080' : '#C9253E',
    dangerSoft: dark ? 'rgba(255,112,128,0.18)' : '#FDE9EC',
    /** Soft lift of cards and rows; on dark surfaces a shadow does not show, so there is none. */
    shadow: dark ? {} : { boxShadow: `0px 6px 18px ${withAlpha(brand, 0.09)}` },
  };
}

export function useTheme(): Theme {
  const system = useColorScheme();
  const { appearance, accent: choice } = useSettings();
  const pcAccent = usePcAccent();
  const dark = appearance === 'system' ? system === 'dark' : appearance === 'dark';
  const accent = choice !== 'pc' && isHex(choice) ? choice : pcAccent;
  return makeTheme(dark, accent);
}

/** The Theme Color set in Card Studio on the PC (the default violet when not paired yet). */
export function usePcAccent(): string {
  const { info } = useConnection();
  return isHex(info?.accentColor) ? info!.accentColor : DEFAULT_ACCENT;
}

export function isHex(value?: string | null): value is string {
  return !!value && /^#[0-9a-f]{6}$/i.test(value);
}

type Rgb = [number, number, number];

function toRgb(hex: string): Rgb {
  const n = parseInt(hex.slice(1), 16);
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
}

function toHex(rgb: Rgb) {
  return `#${rgb.map((v) => Math.round(v).toString(16).padStart(2, '0')).join('')}`;
}

/** WCAG contrast ratio of two colors (1–21). */
function contrast(a: Rgb, b: Rgb) {
  const lum = (c: Rgb) => {
    const [r, g, bl] = c.map((v) => (v / 255 <= 0.04045 ? v / 255 / 12.92 : ((v / 255 + 0.055) / 1.055) ** 2.4));
    return 0.2126 * r + 0.7152 * g + 0.0722 * bl;
  };
  const [x, y] = [lum(a), lum(b)];
  return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
}

/**
 * The deep shade of a theme color used for large surfaces: Card Studio's violet becomes indigo. Darkened until white text
 * reaches a fixed contrast. Warm colors stop earlier (they turn brown), dark mode too (it must stand out from the page).
 */
export function brandShade(hex: string, dark: boolean): string {
  const rgb = toRgb(hex);
  const cool = rgb[2] >= Math.max(rgb[0], rgb[1]);
  const target = dark ? 5.5 : cool ? 9 : 6.5;
  let out = rgb;
  for (let f = 1; f > 0.2 && contrast(out, [255, 255, 255]) < target; f -= 0.02) {
    out = rgb.map((v) => v * f) as Rgb;
  }
  return toHex(out);
}

/** The color, mixed with white until it reads on `background`. */
function readableOn(hex: string, background: string, target: number): string {
  const rgb = toRgb(hex);
  const bg = toRgb(background);
  let out = rgb;
  for (let f = 0; f < 1 && contrast(out, bg) < target; f += 0.04) {
    out = rgb.map((v) => v + (255 - v) * f) as Rgb;
  }
  return toHex(out);
}

function withAlpha(hex: string, alpha: number) {
  return `rgba(${toRgb(hex).join(',')},${alpha})`;
}

/** Khmer and Latin text: Khmer glyphs need a little more line height to not clip. */
export const khmerText = { lineHeight: 26 };

const EN_MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** "2026-10-28T09:41:00" → "28 Oct 2026, 09:41" (month names from the chosen language, see useT().months). */
export function formatDateTime(iso: string | null | undefined, months: readonly string[] = EN_MONTHS) {
  if (!iso) return '';
  const d = new Date(iso);
  if (isNaN(d.getTime())) return iso;
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getDate()} ${months[d.getMonth()]} ${d.getFullYear()}, ${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** "30/09/2028" (the card's ValidUntil) → Date, or null. */
export function parseCardDate(ddMMyyyy: string | null | undefined): Date | null {
  const m = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec((ddMMyyyy || '').trim());
  if (!m) return null;
  const d = new Date(Number(m[3]), Number(m[2]) - 1, Number(m[1]), 23, 59, 59);
  return isNaN(d.getTime()) ? null : d;
}
