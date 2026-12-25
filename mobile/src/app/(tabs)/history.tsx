import { router, useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';
import { ActivityIndicator, FlatList, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { SettingsButton, TileRow, TopPanel, useBottomSpace } from '@/components/layout';
import { Text } from '@/components/Text';
import { Badge, ConnectionBanner, EmptyState } from '@/components/ui';
import { api, ApiError, HistoryPage, PrintItem } from '@/lib/api';
import { usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { formatDateTime, useTheme } from '@/lib/theme';

/** The latest card sides sent to the printer (Card Studio's Print History), all or of one day. */
export default function HistoryScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const [page, setPage] = useState<HistoryPage | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const [day, setDay] = useState<string | null>(null); // 'yyyy-MM-dd', null = all
  const bottom = useBottomSpace();

  const load = useCallback(async () => {
    try {
      setPage(await api.history(pairing, 200));
      setError(null);
    } catch (e) {
      setError((e as ApiError).message);
    } finally {
      setRefreshing(false);
    }
  }, [pairing]);

  useFocusEffect(
    useCallback(() => {
      void load();
    }, [load]),
  );

  const items = page?.items ?? [];
  const days = [...new Set(items.map(dayOf))].filter(Boolean);
  const shownDay = day && days.includes(day) ? day : null; // the day may be gone after a refresh

  return (
    <View style={{ flex: 1 }}>
      <TopPanel title={tr.nav.printed} right={<SettingsButton />}>
        {page && (
          <View style={styles.stats}>
            <Stat label={tr.history.printedToday} value={page.printedToday} />
            <Stat label={tr.history.allTime} value={page.total} />
          </View>
        )}
        {days.length > 1 && (
          <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.days}>
            <DayPill top={tr.students.all} selected={!shownDay} onPress={() => setDay(null)} />
            {days.map((d) => {
              const date = new Date(`${d}T00:00:00`);
              return (
                <DayPill
                  key={d}
                  top={String(date.getDate())}
                  bottom={tr.days[date.getDay()]}
                  label={`${tr.days[date.getDay()]} ${date.getDate()} ${tr.months[date.getMonth()]}`}
                  selected={shownDay === d}
                  onPress={() => setDay(d)}
                />
              );
            })}
          </ScrollView>
        )}
      </TopPanel>

      {!page && !error ? (
        <ActivityIndicator color={t.accent} style={{ marginTop: 40 }} />
      ) : (
        <FlatList
          data={shownDay ? items.filter((r) => dayOf(r) === shownDay) : items}
          keyExtractor={(r, i) => `${r.printedAt}-${r.studentId}-${r.side}-${i}`}
          contentContainerStyle={{ paddingHorizontal: 22, paddingTop: 20, paddingBottom: bottom + 24 }}
          refreshControl={
            <RefreshControl
              refreshing={refreshing}
              onRefresh={() => {
                setRefreshing(true);
                void load();
              }}
              tintColor={t.accent}
            />
          }
          ListHeaderComponent={
            <View style={{ paddingBottom: 12 }}>
              <ConnectionBanner />
            </View>
          }
          ListHeaderComponentStyle={{ marginTop: -12 }}
          ItemSeparatorComponent={() => <View style={{ height: 12 }} />}
          ListEmptyComponent={
            error ? (
              <EmptyState icon="cloud-offline-outline" title={tr.history.cannotLoad} text={error} />
            ) : (
              <EmptyState icon="print-outline" title={tr.history.nothing} text={tr.history.nothingText} />
            )
          }
          renderItem={({ item }) => (
            <TileRow
              icon="card"
              title={item.nameKh || item.nameEn}
              subtitle={`${item.studentId} · ${item.nameEn}`}
              right={
                <Badge
                  label={item.side === 'BACK' ? tr.common.back_side : tr.common.front}
                  tone={item.side === 'BACK' ? 'neutral' : 'accent'}
                />
              }
              onPress={() => router.push({ pathname: '/student/[id]', params: { id: item.studentId } })}>
              <Text style={{ color: t.textMuted, fontSize: 12, lineHeight: 20 }} numberOfLines={1}>
                {formatDateTime(item.printedAt, tr.months)} · {item.printer || item.computer}
              </Text>
            </TileRow>
          )}
        />
      )}
    </View>
  );
}

/** The PC sends local times ("2026-10-28T09:41:00"), so the day is the first part. */
function dayOf(item: PrintItem) {
  return /^\d{4}-\d{2}-\d{2}/.exec(item.printedAt)?.[0] ?? '';
}

function DayPill({
  top,
  bottom,
  label,
  selected,
  onPress,
}: {
  top: string;
  bottom?: string;
  label?: string;
  selected: boolean;
  onPress: () => void;
}) {
  const t = useTheme();
  return (
    <Pressable
      onPress={onPress}
      accessibilityRole="button"
      accessibilityLabel={label}
      accessibilityState={{ selected }}
      style={({ pressed }) => [styles.day, { backgroundColor: selected ? t.brand : t.accentSoft, opacity: pressed ? 0.75 : 1 }]}>
      <Text style={{ color: selected ? t.onBrand : t.text, fontSize: bottom ? 17 : 14, lineHeight: 26, fontWeight: '700' }}>{top}</Text>
      {bottom && <Text style={{ color: selected ? t.onBrandSoft : t.textSoft, fontSize: 11, lineHeight: 18 }}>{bottom}</Text>}
    </Pressable>
  );
}

function Stat({ label, value }: { label: string; value: number }) {
  const t = useTheme();
  return (
    <View style={{ flex: 1 }}>
      <Text style={{ color: t.accent, fontSize: 24, lineHeight: 34, fontWeight: '700' }}>{value.toLocaleString()}</Text>
      <Text style={{ color: t.textSoft, fontSize: 13, lineHeight: 22 }}>{label}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  stats: { flexDirection: 'row', gap: 16, marginHorizontal: 22, marginTop: 4 },
  days: { gap: 10, paddingHorizontal: 22, paddingTop: 16 },
  day: { minWidth: 54, height: 72, paddingHorizontal: 8, borderRadius: 27, alignItems: 'center', justifyContent: 'center' },
});
