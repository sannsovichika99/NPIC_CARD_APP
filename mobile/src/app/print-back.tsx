import { Image } from 'expo-image';
import * as Haptics from 'expo-haptics';
import { useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';
import { ActivityIndicator, Alert, RefreshControl, ScrollView, StyleSheet, Text, View } from 'react-native';
import { Badge, Button, Card, ConnectionBanner, EmptyState } from '@/components/ui';
import { api, ApiError, cardSource, StudentSummary } from '@/lib/api';
import { usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { useTheme } from '@/lib/theme';

/** Card backs printed per tap: one tray load. */
const COPIES = 2;

/** One loaded student, only to draw the back (the same for everyone). */
type Preview = { student: StudentSummary | null; error: string | null };

/**
 * Print Back tab: each tap prints 2 copies of the card back in one tray load, confirmed at the PC.
 * The copies belong to no student, so they are not saved in the print history.
 */
export default function PrintBackScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const [stamp, setStamp] = useState(() => String(Date.now()));
  const [printing, setPrinting] = useState(false);
  const [refreshing, setRefreshing] = useState(false);
  const [preview, setPreview] = useState<Preview | null>(null);

  const load = useCallback(async () => {
    try {
      const page = await api.students(pairing, '', '', 0, 1);
      setPreview({ student: page.items[0] ?? null, error: null });
    } catch (e) {
      setPreview({ student: null, error: (e as ApiError).message });
    } finally {
      setRefreshing(false);
    }
  }, [pairing]);

  // Read again each time the tab is shown: the PC may have loaded another list or design.
  useFocusEffect(
    useCallback(() => {
      void load();
    }, [load]),
  );

  function onRefresh() {
    setRefreshing(true);
    setStamp(String(Date.now()));
    void load();
  }

  function confirmPrint() {
    Alert.alert(tr.backPrint.confirmTitle, tr.backPrint.confirmText(COPIES), [
      { text: tr.common.cancel, style: 'cancel' },
      { text: tr.student.printConfirm, onPress: () => void sendPrint() },
    ]);
  }

  async function sendPrint() {
    setPrinting(true);
    try {
      await api.printBackCopies(pairing, COPIES);
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success);
      Alert.alert(tr.student.printSent, tr.printPc.sentText);
    } catch (e) {
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Error);
      const err = e as ApiError;
      Alert.alert(tr.student.notPrintedTitle, err.status === 404 ? tr.backPrint.updatePc : err.message);
    } finally {
      setPrinting(false);
    }
  }

  return (
    <ScrollView
      contentContainerStyle={styles.page}
      refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} tintColor={t.accent} />}>
      <ConnectionBanner />

      {!preview ? (
        <ActivityIndicator color={t.accent} style={{ marginTop: 24 }} />
      ) : preview.error ? (
        <EmptyState
          icon="cloud-offline-outline"
          title={tr.students.cannotLoad}
          text={preview.error}
          action={<Button title={tr.common.tryAgain} onPress={() => void load()} />}
        />
      ) : !preview.student ? (
        <EmptyState icon="document-outline" title={tr.students.noneLoaded} text={tr.students.noneLoadedText} />
      ) : (
        <>
          <Text style={[styles.caption, { color: t.textSoft, marginHorizontal: 4 }]}>{tr.backPrint.intro(COPIES)}</Text>
          <Card style={{ gap: 12 }}>
            <View style={styles.cardHead}>
              <Text style={[styles.section, { color: t.text }]}>{tr.common.back_side}</Text>
              <Badge label={tr.backPrint.cards(COPIES)} tone="accent" icon="copy-outline" />
            </View>
            <Image
              source={cardSource(pairing, preview.student.studentId, 'back', stamp)}
              style={[styles.card, { borderColor: t.border, backgroundColor: t.surfaceAlt }]}
              contentFit="contain"
              transition={150}
              accessibilityLabel={tr.student.sideOfCard(tr.common.back_side)}
            />
          </Card>
          <Button title={tr.backPrint.print(COPIES)} icon="print" onPress={confirmPrint} busy={printing} />
        </>
      )}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  page: { padding: 16, gap: 12, paddingBottom: 40, flexGrow: 1 },
  caption: { fontSize: 13, lineHeight: 18 },
  section: { fontSize: 17, fontWeight: '700' },
  cardHead: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  card: {
    width: '100%',
    aspectRatio: 84.6 / 54,
    borderRadius: 12,
    borderWidth: StyleSheet.hairlineWidth,
  },
});
