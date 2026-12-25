/**
 * The page shapes of the app:
 *  - HeroScreen: a deep brand header with the subject of the page, and a white rounded sheet with the content over it.
 *  - TopPanel: a white panel with the title, search and filters, above a list on the tinted page background.
 * Both draw their own header, so the navigators hide theirs.
 */
import { StatusBar } from 'expo-status-bar';
import { router, useIsFocused } from 'expo-router';
import { BottomTabBarHeightContext } from 'expo-router/js-tabs';
import { ReactNode, useContext } from 'react';
import { Platform, Pressable, RefreshControl, ScrollView, StyleProp, StyleSheet, View, ViewStyle } from 'react-native';
import Ionicons from '@expo/vector-icons/Ionicons';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { Text } from '@/components/Text';
import type { IconName } from '@/components/ui';
import { useT } from '@/lib/i18n';
import { useTheme } from '@/lib/theme';

const SHEET_RADIUS = 28;

/** Space the last item needs to clear the tab bar (which floats over the page), or the phone's own bottom bar. */
export function useBottomSpace() {
  const tabBar = useContext(BottomTabBarHeightContext);
  const insets = useSafeAreaInsets();
  return tabBar ?? insets.bottom;
}

export function goBack() {
  if (router.canGoBack()) router.back();
  else router.replace('/');
}

/** Round icon button, 44 pt touch target. `onBrand` = on the brand header. */
export function IconButton({
  icon,
  label,
  onPress,
  onBrand,
  style,
}: {
  icon: IconName;
  label: string;
  onPress: () => void;
  onBrand?: boolean;
  style?: StyleProp<ViewStyle>;
}) {
  const t = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole="button"
      accessibilityLabel={label}
      hitSlop={4}
      style={({ pressed }) => [styles.iconButton, { opacity: pressed ? 0.6 : 1 }, style]}>
      <Ionicons name={icon} size={22} color={onBrand ? t.onBrand : t.text} />
    </Pressable>
  );
}

/** Opens Settings; on every tab, at the right of the header. */
export function SettingsButton({ onBrand }: { onBrand?: boolean }) {
  const tr = useT();
  return <IconButton icon="options-outline" label={tr.common.settings} onBrand={onBrand} onPress={() => router.push('/settings')} />;
}

/** The two large, barely visible curves on brand surfaces. */
export function BrandCurves() {
  return (
    <View pointerEvents="none" style={[StyleSheet.absoluteFill, { overflow: 'hidden' }]}>
      <View style={[styles.curve, { width: 340, height: 340, borderRadius: 170, right: -130, top: -90 }]} />
      <View style={[styles.curve, { width: 260, height: 260, borderRadius: 130, left: -120, top: 90 }]} />
    </View>
  );
}

/** Light status bar icons while a screen with a brand header is the one shown. */
export function LightStatusBar() {
  return useIsFocused() ? <StatusBar style="light" /> : null;
}

/** Title bar on the brand color: back (or an empty slot), centered title, one action. */
export function BrandBar({ title, back, right }: { title: string; back?: boolean; right?: ReactNode }) {
  const t = useTheme();
  const tr = useT();
  const insets = useSafeAreaInsets();
  return (
    <View style={[styles.bar, { paddingTop: insets.top + 6 }]}>
      <View style={styles.barSide}>
        {back && <IconButton icon="arrow-back" label={tr.common.back} onBrand onPress={goBack} />}
      </View>
      <Text accessibilityRole="header" style={[styles.barTitle, { color: t.onBrand }]} numberOfLines={1}>
        {title}
      </Text>
      <View style={[styles.barSide, { alignItems: 'flex-end' }]}>{right}</View>
    </View>
  );
}

export function HeroScreen({
  title,
  back,
  right,
  hero,
  children,
  refreshing,
  onRefresh,
}: {
  title: string;
  back?: boolean;
  right?: ReactNode;
  /** On the brand header, under the title. */
  hero?: ReactNode;
  /** In the white sheet. */
  children: ReactNode;
  refreshing?: boolean;
  onRefresh?: () => void;
}) {
  const t = useTheme();
  const bottom = useBottomSpace();
  return (
    <View style={{ flex: 1, backgroundColor: t.brand }}>
      <LightStatusBar />
      <BrandCurves />
      <BrandBar title={title} back={back} right={right} />
      <ScrollView
        contentContainerStyle={{ flexGrow: 1 }}
        keyboardShouldPersistTaps="handled"
        refreshControl={
          onRefresh ? <RefreshControl refreshing={!!refreshing} onRefresh={onRefresh} tintColor={t.onBrand} colors={[t.brand]} /> : undefined
        }>
        {hero ? <View style={styles.hero}>{hero}</View> : <View style={{ height: 10 }} />}
        <View style={[styles.sheet, { backgroundColor: t.surface, paddingBottom: bottom + 28 }]}>
          {children}
          {/* iOS bounces past the end: keep the sheet's color there. */}
          {Platform.OS === 'ios' && <View pointerEvents="none" style={[styles.sheetTail, { backgroundColor: t.surface }]} />}
        </View>
      </ScrollView>
    </View>
  );
}

export function TopPanel({ title, back, right, children }: { title: string; back?: boolean; right?: ReactNode; children?: ReactNode }) {
  const t = useTheme();
  const tr = useT();
  const insets = useSafeAreaInsets();
  return (
    <View style={[styles.panel, t.shadow, { backgroundColor: t.surface, paddingTop: insets.top + 6 }]}>
      <View style={styles.panelHead}>
        {back && <IconButton icon="arrow-back" label={tr.common.back} onPress={goBack} style={{ marginLeft: -12 }} />}
        <Text accessibilityRole="header" style={[styles.panelTitle, { color: t.text }]} numberOfLines={1}>
          {title}
        </Text>
        {right}
      </View>
      {children}
    </View>
  );
}

export function SectionTitle({ children, right, style }: { children: ReactNode; right?: ReactNode; style?: StyleProp<ViewStyle> }) {
  const t = useTheme();
  return (
    <View style={[styles.sectionHead, style]}>
      <Text accessibilityRole="header" style={[styles.section, { color: t.text }]}>
        {children}
      </Text>
      {right}
    </View>
  );
}

/** Pill: filled with the brand color when selected (or when it is the main shortcut). */
export function Chip({
  label,
  icon,
  selected,
  onPress,
  role = 'button',
}: {
  label: string;
  icon?: IconName;
  selected?: boolean;
  onPress: () => void;
  role?: 'button' | 'link';
}) {
  const t = useTheme();
  const fg = selected ? t.onBrand : t.text;
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole={role}
      accessibilityState={role === 'button' ? { selected: !!selected } : undefined}
      hitSlop={{ top: 4, bottom: 4 }}
      style={({ pressed }) => [styles.chip, { backgroundColor: selected ? t.brand : t.accentSoft, opacity: pressed ? 0.75 : 1 }]}>
      {icon && <Ionicons name={icon} size={16} color={selected ? t.onBrand : t.accent} />}
      <Text style={{ color: fg, fontWeight: selected ? '600' : '500', fontSize: 14, lineHeight: 22 }}>{label}</Text>
    </Pressable>
  );
}

/** Two or three choices in one pill. `onBrand` = on the brand header (the selected one is white). */
export function Segmented<K extends string>({
  items,
  value,
  onChange,
  onBrand,
  style,
}: {
  items: { key: K; label: string; icon?: IconName }[];
  value: K;
  onChange: (key: K) => void;
  onBrand?: boolean;
  style?: StyleProp<ViewStyle>;
}) {
  const t = useTheme();
  return (
    <View accessibilityRole="tablist" style={[styles.segment, { backgroundColor: onBrand ? t.brandOverlay : t.accentSoft }, style]}>
      {items.map((item) => {
        const on = item.key === value;
        const fg = onBrand ? (on ? t.brand : t.onBrand) : on ? t.onBrand : t.textSoft;
        return (
          <Pressable
            key={item.key}
            onPress={() => !on && onChange(item.key)}
            accessibilityRole="tab"
            accessibilityState={{ selected: on }}
            hitSlop={{ top: 4, bottom: 4 }}
            style={[styles.segmentItem, on && { backgroundColor: onBrand ? '#FFFFFF' : t.brand }]}>
            {item.icon && <Ionicons name={item.icon} size={16} color={fg} />}
            <Text style={{ color: fg, fontWeight: '600', fontSize: 14, lineHeight: 22 }} numberOfLines={1}>
              {item.label}
            </Text>
          </Pressable>
        );
      })}
    </View>
  );
}

/** List row: a brand tile with an icon (or `lead`, e.g. a photo) on the left edge, title and subtitle. */
export function TileRow({
  icon,
  lead,
  title,
  subtitle,
  children,
  right,
  onPress,
  style,
}: {
  icon?: IconName;
  lead?: ReactNode;
  title: string;
  subtitle?: string;
  /** Under the subtitle, e.g. badges. */
  children?: ReactNode;
  /** Defaults to a chevron when the row can be pressed. */
  right?: ReactNode;
  onPress?: () => void;
  style?: StyleProp<ViewStyle>;
}) {
  const t = useTheme();
  return (
    <Pressable
      onPress={onPress}
      disabled={!onPress}
      accessibilityRole={onPress ? 'button' : undefined}
      style={({ pressed }) => [styles.tileRow, t.shadow, { backgroundColor: pressed ? t.surfaceAlt : t.surface }, style]}>
      {lead ?? (
        <View style={[styles.tile, { backgroundColor: t.brand }]}>
          <Ionicons name={icon ?? 'ellipse'} size={22} color={t.onBrand} />
        </View>
      )}
      <View style={styles.tileText}>
        <Text style={[styles.tileTitle, { color: t.text }]} numberOfLines={lead ? 1 : 2}>
          {title}
        </Text>
        {subtitle ? (
          <Text style={{ color: t.textMuted, fontSize: 13, lineHeight: 20 }} numberOfLines={1}>
            {subtitle}
          </Text>
        ) : null}
        {children}
      </View>
      {right ?? (onPress ? <Ionicons name="chevron-forward" size={18} color={t.accent} /> : null)}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  iconButton: { width: 44, height: 44, alignItems: 'center', justifyContent: 'center', borderRadius: 22 },
  curve: { position: 'absolute', backgroundColor: 'rgba(255,255,255,0.045)' },
  bar: { flexDirection: 'row', alignItems: 'center', paddingHorizontal: 10, paddingBottom: 6 },
  barSide: { width: 48, minHeight: 44 },
  barTitle: { flex: 1, fontSize: 17, lineHeight: 28, fontWeight: '600', textAlign: 'center' },
  hero: { paddingHorizontal: 22, paddingTop: 8, paddingBottom: 24 },
  sheet: { flexGrow: 1, borderTopLeftRadius: SHEET_RADIUS, borderTopRightRadius: SHEET_RADIUS, paddingHorizontal: 20, paddingTop: 24, gap: 16 },
  sheetTail: { position: 'absolute', left: 0, right: 0, top: '100%', height: 600 },
  panel: { borderBottomLeftRadius: SHEET_RADIUS, borderBottomRightRadius: SHEET_RADIUS, paddingBottom: 18, zIndex: 1 },
  panelHead: { flexDirection: 'row', alignItems: 'center', gap: 4, paddingLeft: 22, paddingRight: 10, minHeight: 48 },
  panelTitle: { flex: 1, fontSize: 25, lineHeight: 38, fontWeight: '700' },
  sectionHead: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: 10 },
  section: { fontSize: 17, lineHeight: 28, fontWeight: '700', flexShrink: 1 },
  chip: { flexDirection: 'row', alignItems: 'center', gap: 7, borderRadius: 20, paddingHorizontal: 16, minHeight: 38 },
  segment: { flexDirection: 'row', borderRadius: 22, padding: 4 },
  segmentItem: {
    flexGrow: 1,
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 6,
    borderRadius: 18,
    paddingHorizontal: 14,
    minHeight: 36,
  },
  tileRow: { flexDirection: 'row', alignItems: 'center', gap: 14, borderRadius: 14, paddingRight: 14, minHeight: 72 },
  tile: { width: 54, alignSelf: 'stretch', borderRadius: 14, alignItems: 'center', justifyContent: 'center' },
  tileText: { flex: 1, paddingVertical: 10 },
  tileTitle: { fontSize: 15, lineHeight: 24, fontWeight: '600' },
});
