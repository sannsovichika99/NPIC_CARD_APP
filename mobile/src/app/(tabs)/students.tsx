import Ionicons from '@expo/vector-icons/Ionicons';
import { router, useFocusEffect, useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useRef, useState } from 'react';
import { ActivityIndicator, FlatList, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { Chip, SettingsButton, TileRow, TopPanel, useBottomSpace } from '@/components/layout';
import { Text, TextInput } from '@/components/Text';
import { Badge, ConnectionBanner, EmptyState, StudentPhoto } from '@/components/ui';
import { api, ApiError, StudentFilter, StudentSummary } from '@/lib/api';
import { useConnection, usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { useTheme } from '@/lib/theme';

const PAGE = 50;
const FILTERS: StudentFilter[] = ['', 'nophoto', 'notprinted', 'nocard'];

/**
 * The student list loaded in Card Studio on the PC: search, filter, open a student.
 * The Home tab opens it with `?filter=nophoto|notprinted|nocard&at=<time>` (`at` makes the same filter apply again).
 */
export default function StudentsScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const bottom = useBottomSpace();
  const { info, refresh: refreshInfo } = useConnection();
  const params = useLocalSearchParams<{ filter?: string; at?: string }>();
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState<StudentFilter>(() => toFilter(params.filter));

  // Opened again from Home with another filter: show it (state adjusted during render, not in an effect).
  const asked = `${params.filter ?? ''}|${params.at ?? ''}`;
  const [lastAsked, setLastAsked] = useState(asked);
  if (asked !== lastAsked) {
    setLastAsked(asked);
    if (params.filter !== undefined) {
      setFilter(toFilter(params.filter));
      setQuery('');
    }
  }
  const [items, setItems] = useState<StudentSummary[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const requestNo = useRef(0); // drops answers to older searches that arrive late

  const load = useCallback(
    async (offset: number) => {
      const no = ++requestNo.current;
      try {
        const page = await api.students(pairing, query.trim(), filter, offset, PAGE);
        if (no !== requestNo.current) return;
        setItems((old) => (offset === 0 ? page.items : [...old, ...page.items]));
        setTotal(page.total);
        setError(null);
      } catch (e) {
        if (no === requestNo.current) setError((e as ApiError).message);
      } finally {
        if (no === requestNo.current) {
          setLoading(false);
          setRefreshing(false);
        }
      }
    },
    [pairing, query, filter],
  );

  // New search / filter → first page (typing waits 250 ms).
  useEffect(() => {
    setLoading(true);
    const timer = setTimeout(() => load(0), query ? 250 : 0);
    return () => clearTimeout(timer);
  }, [load, query]);

  // Back on this tab (e.g. after taking a photo) → fresh photos and badges. Only on focus, not per keystroke.
  const loadRef = useRef(load);
  loadRef.current = load;
  const firstFocus = useRef(true);
  useFocusEffect(
    useCallback(() => {
      if (firstFocus.current) firstFocus.current = false; // the effect above loads the first page
      else void loadRef.current(0);
    }, []),
  );

  const onRefresh = () => {
    setRefreshing(true);
    void refreshInfo();
    void load(0);
  };

  const filters: { key: StudentFilter; label: string }[] = [
    { key: '', label: tr.students.all },
    { key: 'nophoto', label: tr.common.noPhoto },
    { key: 'notprinted', label: tr.common.notPrinted },
    { key: 'nocard', label: tr.common.noRfidCard },
  ];

  return (
    <View style={{ flex: 1 }}>
      <TopPanel title={tr.nav.students} right={<SettingsButton />}>
        <View style={[styles.search, { backgroundColor: t.surfaceAlt }]}>
          <Ionicons name="search-outline" size={18} color={t.textMuted} />
          <TextInput
            value={query}
            onChangeText={setQuery}
            placeholder={tr.students.search}
            placeholderTextColor={t.textMuted}
            style={[styles.searchInput, { color: t.text }]}
            autoCorrect={false}
            clearButtonMode="while-editing"
            returnKeyType="search"
          />
        </View>
        <ScrollView
          horizontal
          showsHorizontalScrollIndicator={false}
          keyboardShouldPersistTaps="handled"
          contentContainerStyle={styles.chips}>
          {filters.map((f) => (
            <Chip key={f.key} label={f.label} selected={f.key === filter} onPress={() => setFilter(f.key)} />
          ))}
        </ScrollView>
      </TopPanel>
      <FlatList
        data={items}
        keyExtractor={(s) => s.studentId}
        ListHeaderComponent={
          <View style={{ gap: 12, paddingBottom: 12 }}>
            <ConnectionBanner />
            {info && (
              <Text style={{ color: t.textSoft, fontSize: 13, lineHeight: 22 }}>
                {loading ? tr.common.loading : tr.students.count(total, info.students)} · {tr.students.withPhoto(info.withPhoto)} ·{' '}
                {tr.students.printedCount(info.printed)}
              </Text>
            )}
          </View>
        }
        contentContainerStyle={{ paddingHorizontal: 22, paddingTop: 16, paddingBottom: bottom + 24 }}
        refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} tintColor={t.accent} />}
        onEndReachedThreshold={0.5}
        onEndReached={() => {
          if (!loading && items.length < total) void load(items.length);
        }}
        keyboardShouldPersistTaps="handled"
        renderItem={({ item }) => <StudentRow s={item} />}
        ItemSeparatorComponent={() => <View style={{ height: 12 }} />}
        ListEmptyComponent={
          loading ? (
            <ActivityIndicator color={t.accent} style={{ marginTop: 40 }} />
          ) : error ? (
            <EmptyState icon="cloud-offline-outline" title={tr.students.cannotLoad} text={error} />
          ) : info?.students === 0 ? (
            <EmptyState
              icon="document-outline"
              title={tr.students.noneLoaded}
              text={tr.students.noneLoadedText}
            />
          ) : (
            <EmptyState icon="search-outline" title={tr.students.noMatch} text={tr.students.noMatchText} />
          )
        }
        ListFooterComponent={items.length > 0 && items.length < total ? <ActivityIndicator color={t.accent} style={{ margin: 16 }} /> : undefined}
      />
    </View>
  );
}

function toFilter(value?: string): StudentFilter {
  return FILTERS.includes(value as StudentFilter) ? (value as StudentFilter) : '';
}

function StudentRow({ s }: { s: StudentSummary }) {
  const tr = useT();
  return (
    <TileRow
      lead={<StudentPhoto student={s} width={76} radius={14} />}
      title={s.nameKh || s.nameEn}
      subtitle={`${s.studentId} · ${s.nameEn}`}
      onPress={() => router.push({ pathname: '/student/[id]', params: { id: s.studentId } })}>
      <View style={styles.badges}>
        {!s.hasPhoto && <Badge label={tr.common.noPhoto} tone="warning" icon="camera-outline" />}
        {s.printedAt ? <Badge label={tr.common.printed} tone="success" icon="checkmark" /> : <Badge label={tr.common.notPrinted} />}
        {s.rfidUid && <Badge label={tr.common.rfid} tone="accent" icon="radio-outline" />}
      </View>
    </TileRow>
  );
}

const styles = StyleSheet.create({
  search: { flexDirection: 'row', alignItems: 'center', gap: 10, marginHorizontal: 22, marginTop: 6, paddingHorizontal: 16, borderRadius: 24 },
  searchInput: { flex: 1, minHeight: 48, paddingVertical: 10, fontSize: 15 },
  chips: { gap: 8, paddingHorizontal: 22, paddingTop: 14 },
  badges: { flexDirection: 'row', gap: 6, marginTop: 4, flexWrap: 'wrap' },
});
