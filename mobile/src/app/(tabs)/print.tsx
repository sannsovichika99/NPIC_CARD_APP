import Ionicons from '@expo/vector-icons/Ionicons';
import * as Haptics from 'expo-haptics';
import { router, useFocusEffect } from 'expo-router';
import { useCallback, useRef, useState } from 'react';
import { ActivityIndicator, Alert, StyleSheet, View } from 'react-native';
import { CardPreview } from '@/components/CardPreview';
import { HeroScreen, SectionTitle, Segmented, SettingsButton, TileRow } from '@/components/layout';
import { BACK_COPIES, CardSide, PrintButtons } from '@/components/PrintButtons';
import { Text } from '@/components/Text';
import { Badge, Button, ConnectionBanner, EmptyState, StudentPhoto } from '@/components/ui';
import { api, ApiError, cardSource, PcSelection } from '@/lib/api';
import { usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { khmerText, useTheme } from '@/lib/theme';

/** How often the screen re-reads the PC's selection while it is shown. */
const POLL_MS = 3000;

type Side = CardSide;

/**
 * Print tab: the student(s) selected in Card Studio on the PC, with their card, and one button that starts
 * Print Selected there. Follows the PC while open, so picking another student on the PC updates this screen.
 */
export default function PrintScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const [sel, setSel] = useState<PcSelection | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [side, setSide] = useState<Side>('front');
  const [stamp, setStamp] = useState(() => String(Date.now()));
  const [refreshing, setRefreshing] = useState(false);
  const [printing, setPrinting] = useState<Side | null>(null); // the side being sent to the PC
  const shownKey = useRef<string | null>(null); // students shown last: a new selection takes the PC's side

  const load = useCallback(async () => {
    try {
      const next = await api.selected(pairing);
      const key = next.students.map((s) => `${s.studentId}:${s.photoVersion}`).join(',');
      if (key !== shownKey.current) {
        shownKey.current = key;
        setSide(next.side);
        setStamp(String(Date.now())); // fresh card pictures for the new students / photos
      }
      setSel(next);
      setError(null);
    } catch (e) {
      const err = e as ApiError;
      setError(err.status === 404 ? tr.printPc.updatePc : err.message);
    } finally {
      setRefreshing(false);
    }
  }, [pairing, tr]);

  // Shown → read now, then keep following the PC; hidden → stop.
  useFocusEffect(
    useCallback(() => {
      void load();
      const timer = setInterval(() => void load(), POLL_MS);
      return () => clearInterval(timer);
    }, [load]),
  );

  const students = sel?.students ?? [];
  const nameOf = (s: Side) => (s === 'front' ? tr.common.front : tr.common.back_side);

  /** Print Front / Print Back: shows that side in the preview, then asks before printing it. */
  function confirmPrint(printSide: Side) {
    if (students.length === 0) return;
    setSide(printSide);
    const names = students.map((s) => s.nameEn || s.studentId).join(', ');
    Alert.alert(tr.printPc.confirmTitle, tr.printPc.confirmText(nameOf(printSide), names), [
      { text: tr.common.cancel, style: 'cancel' },
      { text: tr.student.printConfirm, onPress: () => void sendPrint(printSide) },
    ]);
  }

  async function sendPrint(printSide: Side) {
    setPrinting(printSide);
    try {
      await api.printSelected(
        pairing,
        students.map((s) => s.studentId),
        printSide,
      );
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success);
      Alert.alert(tr.student.printSent, tr.printPc.sentText);
    } catch (e) {
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Error);
      const err = e as ApiError;
      Alert.alert(tr.student.notPrintedTitle, err.status === 404 ? tr.printPc.updatePc : err.message);
    } finally {
      setPrinting(null);
      void load(); // the selection or the busy state may have changed
    }
  }

  return (
    <HeroScreen
      title={tr.nav.print}
      right={<SettingsButton onBrand />}
      refreshing={refreshing}
      onRefresh={() => {
        setRefreshing(true);
        setStamp(String(Date.now()));
        void load();
      }}
      hero={
        students.length > 0 && (
          /* ---- Who is selected on the PC ---- */
          <View style={{ gap: 14 }}>
            <View style={styles.titleRow}>
              <View style={styles.liveDot} />
              <Text style={{ color: t.onBrandSoft, fontSize: 13, lineHeight: 20, flex: 1 }}>{tr.printPc.live}</Text>
            </View>
            {students.map((s) => (
              <View key={s.studentId} style={styles.student}>
                <StudentPhoto student={s} width={58} radius={12} />
                <View style={{ flex: 1 }}>
                  <Text style={[styles.nameKh, khmerText, { color: t.onBrand }]} numberOfLines={1}>
                    {s.nameKh || s.nameEn}
                  </Text>
                  <Text style={[styles.nameEn, { color: t.onBrandSoft }]} numberOfLines={1}>
                    {s.nameEn}
                  </Text>
                  <Text style={{ color: t.onBrand, fontWeight: '600', lineHeight: 22 }}>{s.studentId}</Text>
                </View>
                <Badge
                  label={s.printedAt ? tr.common.printed : tr.common.notPrinted}
                  tone="onBrand"
                  icon={s.printedAt ? 'checkmark' : undefined}
                />
              </View>
            ))}
            {students.length > 1 && <Text style={{ color: t.onBrandSoft, fontSize: 13, lineHeight: 20 }}>{tr.printPc.oneLoad}</Text>}
          </View>
        )
      }>
      <ConnectionBanner />

      {!sel && !error ? (
        <ActivityIndicator color={t.accent} style={{ marginVertical: 40 }} />
      ) : error && !sel ? (
        <EmptyState icon="alert-circle-outline" title={tr.printPc.cannotLoad} text={error} action={<Button title={tr.common.tryAgain} onPress={load} />} />
      ) : students.length === 0 ? (
        <EmptyState icon="desktop-outline" title={tr.printPc.none} text={tr.printPc.noneText} />
      ) : (
        <>
          {/* ---- Side and card preview ---- */}
          <SectionTitle
            right={
              <Segmented
                items={[
                  { key: 'front', label: tr.common.front },
                  { key: 'back', label: tr.common.back_side },
                ]}
                value={side}
                onChange={setSide}
              />
            }>
            {tr.student.card}
          </SectionTitle>
          {students.map((s) => (
            <CardPreview key={s.studentId} source={cardSource(pairing, s.studentId, side, stamp)} label={tr.student.sideOfCard(nameOf(side))} />
          ))}

          {sel?.busy && (
            <View style={[styles.busy, { backgroundColor: t.warningSoft }]}>
              <Ionicons name="hourglass-outline" size={18} color={t.warning} />
              <Text style={{ flex: 1, color: t.warning, lineHeight: 22 }}>{sel.busy}</Text>
            </View>
          )}

          <PrintButtons side={side} printing={printing} disabled={!!sel?.busy} onPrint={confirmPrint} />
        </>
      )}

      {/* Print Back has no place in the menu: it opens from here. */}
      <TileRow icon="copy" title={tr.nav.printBack} subtitle={tr.backPrint.cards(BACK_COPIES)} onPress={() => router.push('/print-back')} />
    </HeroScreen>
  );
}

const styles = StyleSheet.create({
  titleRow: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  liveDot: { width: 8, height: 8, borderRadius: 4, backgroundColor: '#5BE49B' },
  student: { flexDirection: 'row', alignItems: 'center', gap: 14 },
  nameKh: { fontSize: 18, fontWeight: '700' },
  nameEn: { fontSize: 13, lineHeight: 20, textTransform: 'uppercase' },
  busy: { flexDirection: 'row', gap: 10, alignItems: 'center', padding: 14, borderRadius: 16 },
});
