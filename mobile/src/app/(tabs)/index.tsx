import Ionicons from '@expo/vector-icons/Ionicons';
import { router, useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { BrandCurves, Chip, SectionTitle, SettingsButton, TileRow, useBottomSpace } from '@/components/layout';
import { Text } from '@/components/Text';
import { Badge, Card, ConnectionBanner, EmptyState, IconName } from '@/components/ui';
import { api, HistoryPage, StudentFilter } from '@/lib/api';
import { useConnection, usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { formatDateTime, useTheme } from '@/lib/theme';

const RECENT = 4;

/**
 * Home: which PC the phone works with, shortcuts, how far the cards are (photos, printed, RFID), what is left to do
 * (each card and line opens the student list already filtered) and the latest prints.
 */
export default function HomeScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const { info, error, refresh } = useConnection();
  const insets = useSafeAreaInsets();
  const bottom = useBottomSpace();
  const [history, setHistory] = useState<HistoryPage | null>(null);
  const [hour, setHour] = useState(() => new Date().getHours());
  const [refreshing, setRefreshing] = useState(false);

  const loadHistory = useCallback(async () => {
    try {
      setHistory(await api.history(pairing, RECENT));
    } catch {
      // the connection banner already says what is wrong; keep the last list shown
    }
  }, [pairing]);

  // Back on Home (after a photo, a print…) → fresh counts and prints.
  useFocusEffect(
    useCallback(() => {
      setHour(new Date().getHours());
      void refresh();
      void loadHistory();
    }, [refresh, loadHistory]),
  );

  const onRefresh = async () => {
    setRefreshing(true);
    await Promise.all([refresh(), loadHistory()]);
    setRefreshing(false);
  };

  const openStudents = (filter: StudentFilter) =>
    router.navigate({ pathname: '/students', params: { filter, at: stamp() } });

  const total = info?.students ?? 0;
  const steps: { filter: StudentFilter; done: number; icon: IconName; title: string; todo: (n: number) => string }[] = info
    ? [
        { filter: 'nophoto', done: info.withPhoto, icon: 'camera', title: tr.home.photos, todo: tr.home.noPhoto },
        { filter: 'notprinted', done: info.printed, icon: 'print', title: tr.home.printed, todo: tr.home.notPrinted },
        { filter: 'nocard', done: info.withCard, icon: 'radio', title: tr.home.rfid, todo: tr.home.noCard },
      ]
    : [];
  const todo = steps.filter((s) => total > s.done);

  return (
    <ScrollView
      contentContainerStyle={{ paddingTop: insets.top + 6, paddingBottom: bottom + 24, gap: 20 }}
      refreshControl={
        <RefreshControl refreshing={refreshing} onRefresh={onRefresh} tintColor={t.accent} progressViewOffset={insets.top} />
      }>
      {/* Who and where */}
      <View style={styles.side}>
        <View style={styles.topRow}>
          <SettingsButton />
          <Pressable
            onPress={() => router.push('/pc')}
            accessibilityRole="button"
            accessibilityLabel={tr.home.pc}
            hitSlop={4}
            style={({ pressed }) => [styles.pc, { backgroundColor: t.brand, opacity: pressed ? 0.75 : 1 }]}>
            <Ionicons name="desktop-outline" size={20} color={t.onBrand} />
            <View style={[styles.pcDot, { backgroundColor: error ? t.warning : '#2FBF71', borderColor: t.background }]} />
          </Pressable>
        </View>
        <Text accessibilityRole="header" style={[styles.greeting, { color: t.text }]}>
          {tr.home.greeting(hour)}
        </Text>
        <Text style={{ color: t.textSoft, fontSize: 15, lineHeight: 24 }} numberOfLines={1}>
          {tr.home.onPc(info?.computer || pairing.pcName)}
        </Text>
        <Text style={{ color: error ? t.warning : t.textMuted, fontSize: 13, lineHeight: 22 }} numberOfLines={1}>
          {error ? tr.pc.notAnswering : info?.source ? tr.home.list(info.source) : tr.pc.noList}
        </Text>
      </View>

      {/* Shortcuts */}
      <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.chips}>
        <Chip role="link" selected icon="scan-outline" label={tr.home.checkCard} onPress={() => router.navigate('/scan')} />
        <Chip role="link" icon="search-outline" label={tr.home.findStudent} onPress={() => router.navigate('/students')} />
        <Chip role="link" icon="card-outline" label={tr.nav.printBack} onPress={() => router.push('/print-back')} />
        <Chip role="link" icon="time-outline" label={tr.home.history} onPress={() => router.navigate('/history')} />
      </ScrollView>

      {error && (
        <View style={styles.side}>
          <ConnectionBanner />
        </View>
      )}

      {info && !info.photoFolderOk && (
        <View style={[styles.notice, { backgroundColor: t.warningSoft }]}>
          <Ionicons name="folder-open-outline" size={18} color={t.warning} />
          <Text style={{ color: t.warning, flex: 1, lineHeight: 22 }}>{tr.pc.photoFolderMissing}</Text>
        </View>
      )}

      {info && total === 0 && (
        <View style={styles.side}>
          <Card>
            <EmptyState icon="document-outline" title={tr.students.noneLoaded} text={tr.students.noneLoadedText} />
          </Card>
        </View>
      )}

      {/* Progress: one card per step */}
      {info && total > 0 && (
        <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.cards}>
          {steps.map((s) => (
            <ProgressCard
              key={s.filter}
              icon={s.icon}
              title={s.title}
              value={s.done}
              total={total}
              onPress={s.done < total ? () => openStudents(s.filter) : undefined}
            />
          ))}
        </ScrollView>
      )}

      {/* To do: each line opens the filtered list */}
      {info && total > 0 && (
        <View style={[styles.side, styles.list]}>
          <SectionTitle>{tr.home.todo}</SectionTitle>
          {todo.length === 0 ? (
            <Card style={styles.allDone}>
              <Ionicons name="checkmark-circle" size={32} color={t.success} />
              <View style={{ flex: 1 }}>
                <Text style={{ color: t.text, fontSize: 15, lineHeight: 24, fontWeight: '600' }}>{tr.home.allDone}</Text>
                <Text style={{ color: t.textSoft, lineHeight: 22 }}>{tr.home.allDoneText}</Text>
              </View>
            </Card>
          ) : (
            todo.map((s) => (
              <TileRow key={s.filter} icon={s.icon} title={s.todo(total - s.done)} onPress={() => openStudents(s.filter)} />
            ))
          )}
        </View>
      )}

      {/* Latest prints */}
      {history && (
        <View style={[styles.side, styles.list]}>
          <SectionTitle
            right={
              history.total > 0 && (
                <Pressable onPress={() => router.navigate('/history')} hitSlop={12} accessibilityRole="link">
                  <Text style={{ color: t.accent, fontWeight: '600', lineHeight: 24 }}>{tr.home.seeAll}</Text>
                </Pressable>
              )
            }>
            {tr.home.recent}
          </SectionTitle>
          {history.items.length === 0 ? (
            <Text style={{ color: t.textSoft, lineHeight: 22 }}>{tr.home.nothingPrinted}</Text>
          ) : (
            history.items.map((item, i) => (
              <TileRow
                key={`${item.printedAt}-${item.studentId}-${item.side}-${i}`}
                icon="card"
                title={item.nameKh || item.nameEn}
                subtitle={`${item.studentId} · ${formatDateTime(item.printedAt, tr.months)}`}
                right={
                  <Badge
                    label={item.side === 'BACK' ? tr.common.back_side : tr.common.front}
                    tone={item.side === 'BACK' ? 'neutral' : 'accent'}
                  />
                }
                onPress={() => router.push({ pathname: '/student/[id]', params: { id: item.studentId } })}
              />
            ))
          )}
        </View>
      )}
    </ScrollView>
  );
}

/** Makes each tap on a To do line a new route, so the list applies the filter again after it was changed there. */
function stamp() {
  return String(Date.now());
}

function ProgressCard({
  icon,
  title,
  value,
  total,
  onPress,
}: {
  icon: IconName;
  title: string;
  value: number;
  total: number;
  onPress?: () => void;
}) {
  const t = useTheme();
  const tr = useT();
  const share = total > 0 ? Math.min(1, value / total) : 0;
  const done = value >= total;
  // Never "100%" while something is left.
  const percent = done ? 100 : Math.min(99, Math.round(share * 100));
  return (
    <Pressable
      onPress={onPress}
      disabled={!onPress}
      accessible
      accessibilityRole={onPress ? 'button' : undefined}
      accessibilityLabel={`${title}: ${value} / ${total}`}
      style={({ pressed }) => [styles.progress, { backgroundColor: t.brand, opacity: pressed ? 0.88 : 1 }]}>
      <BrandCurves />
      <View style={styles.progressTop}>
        <Ionicons name={done ? 'checkmark-circle' : icon} size={22} color={t.onBrand} />
        <Text style={[styles.tabular, { color: t.onBrandSoft, fontSize: 13, lineHeight: 20 }]}>
          {value.toLocaleString()} / {total.toLocaleString()}
        </Text>
      </View>
      <Text style={[styles.progressTitle, { color: t.onBrand }]} numberOfLines={3}>
        {title}
      </Text>
      <View style={{ gap: 6 }}>
        <View style={styles.progressTop}>
          <Text style={{ color: t.onBrandSoft, fontSize: 13, lineHeight: 20 }}>{done ? tr.home.done : tr.home.left(total - value)}</Text>
          <Text style={[styles.tabular, { color: t.onBrand, fontSize: 13, lineHeight: 20, fontWeight: '600' }]}>{percent}%</Text>
        </View>
        <View style={styles.track}>
          <View style={[styles.fill, { width: `${share * 100}%` }]} />
        </View>
      </View>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  side: { paddingHorizontal: 22 },
  topRow: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', marginLeft: -10, marginBottom: 10 },
  pc: { width: 44, height: 44, borderRadius: 22, alignItems: 'center', justifyContent: 'center' },
  pcDot: { position: 'absolute', right: -1, bottom: -1, width: 14, height: 14, borderRadius: 7, borderWidth: 2.5 },
  greeting: { fontSize: 28, lineHeight: 42, fontWeight: '700' },
  chips: { gap: 10, paddingHorizontal: 22 },
  notice: { flexDirection: 'row', gap: 10, padding: 14, borderRadius: 16, alignItems: 'center', marginHorizontal: 22 },
  cards: { gap: 14, paddingHorizontal: 22 },
  progress: { width: 158, minHeight: 200, borderRadius: 20, padding: 16, justifyContent: 'space-between', gap: 14, overflow: 'hidden' },
  progressTop: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: 8 },
  progressTitle: { fontSize: 18, lineHeight: 28, fontWeight: '600' },
  tabular: { fontVariant: ['tabular-nums'] },
  track: { height: 4, borderRadius: 2, backgroundColor: 'rgba(255,255,255,0.25)', overflow: 'hidden' },
  fill: { height: '100%', borderRadius: 2, backgroundColor: '#FFFFFF' },
  list: { gap: 12 },
  allDone: { flexDirection: 'row', alignItems: 'center', gap: 14 },
});
