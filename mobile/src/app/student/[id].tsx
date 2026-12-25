import Ionicons from '@expo/vector-icons/Ionicons';
import * as Haptics from 'expo-haptics';
import { useLocalSearchParams } from 'expo-router';
import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, Alert, StyleSheet, View } from 'react-native';
import { CardPreview } from '@/components/CardPreview';
import { HeroScreen, SectionTitle, Segmented, SettingsButton } from '@/components/layout';
import { CardSide, PrintButtons } from '@/components/PrintButtons';
import { Text } from '@/components/Text';
import { Badge, Button, EmptyState, Row, StudentPhoto } from '@/components/ui';
import { api, ApiError, cardSource, StudentDetail } from '@/lib/api';
import { useConnection, usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { CameraDeniedError, PhotoSource, takeStudentPhoto } from '@/lib/photo';
import { formatDateTime, parseCardDate, useTheme } from '@/lib/theme';

/** Columns already shown in the details; any other column of the imported list is listed under them. */
const KNOWN = new Set(
  ['StudentId', 'NameKh', 'NameEn', 'Gender', 'DateOfBirth', 'Faculty', 'Level', 'Generation', 'ValidUntil', 'QrData'].map((k) =>
    k.toLowerCase(),
  ),
);

export default function StudentScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const { refresh: refreshInfo } = useConnection();
  const { id } = useLocalSearchParams<{ id: string }>();
  const [student, setStudent] = useState<StudentDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [refreshing, setRefreshing] = useState(false);
  const [side, setSide] = useState<CardSide>('front');
  const [upload, setUpload] = useState<{ progress: number } | null>(null);
  const [cardStamp, setCardStamp] = useState(() => String(Date.now()));
  const [printing, setPrinting] = useState<CardSide | null>(null); // the side being sent to the PC

  const load = useCallback(async () => {
    try {
      setStudent(await api.student(pairing, id));
      setError(null);
    } catch (e) {
      setError((e as ApiError).message);
    } finally {
      setRefreshing(false);
    }
  }, [pairing, id]);

  useEffect(() => {
    void load();
  }, [load]);

  async function newPhoto(source: PhotoSource) {
    if (!student) return;
    let uri: string | null;
    try {
      uri = await takeStudentPhoto(source);
    } catch (e) {
      Alert.alert(tr.student.photo, e instanceof CameraDeniedError ? tr.camera.denied : (e as Error).message);
      return;
    }
    if (!uri) return;

    setUpload({ progress: 0 });
    try {
      const result = await api.uploadPhoto(pairing, student.studentId, uri, (progress) => setUpload({ progress }));
      setStudent({ ...student, ...result.student });
      setCardStamp(String(Date.now())); // the card now shows the new photo
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success);
      void refreshInfo();
      Alert.alert(
        tr.student.saved,
        result.replaced ? tr.student.savedReplaced : tr.student.savedNew,
      );
    } catch (e) {
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Error);
      Alert.alert(tr.student.notSaved, (e as ApiError).message);
    } finally {
      setUpload(null);
    }
  }

  function confirmPhoto(source: PhotoSource) {
    if (!student?.hasPhoto) return void newPhoto(source);
    Alert.alert(tr.student.replaceTitle, tr.student.replaceText(student.nameEn || student.studentId), [
      { text: tr.common.cancel, style: 'cancel' },
      { text: tr.student.replace, onPress: () => void newPhoto(source) },
    ]);
  }

  /**
   * Print Front / Print Back: shows that side in the preview, asks, then Card Studio selects this student and side and
   * starts Print Selected on the PC.
   */
  function confirmPrint(printSide: CardSide) {
    if (!student) return;
    setSide(printSide);
    const sideName = printSide === 'front' ? tr.common.front : tr.common.back_side;
    Alert.alert(tr.student.printTitle, tr.student.printText(sideName, student.nameEn || student.studentId), [
      { text: tr.common.cancel, style: 'cancel' },
      { text: tr.student.printConfirm, onPress: () => void sendPrint(printSide) },
    ]);
  }

  async function sendPrint(printSide: CardSide) {
    if (!student) return;
    setPrinting(printSide);
    try {
      await api.print(pairing, student.studentId, printSide);
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Success);
      Alert.alert(tr.student.printSent, tr.student.printSentText);
    } catch (e) {
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Error);
      Alert.alert(tr.student.notPrintedTitle, (e as ApiError).message);
    } finally {
      setPrinting(null);
    }
  }

  if (!student) {
    return (
      <HeroScreen title={id} back>
        {error ? (
          <EmptyState icon="alert-circle-outline" title={tr.student.cannotOpen} text={error} action={<Button title={tr.common.tryAgain} onPress={load} />} />
        ) : (
          <ActivityIndicator color={t.accent} style={{ marginTop: 40 }} />
        )}
      </HeroScreen>
    );
  }

  const valid = parseCardDate(student.validUntil);
  const expired = valid ? valid.getTime() < Date.now() : false;
  const extra = Object.entries(student.columns).filter(([k, v]) => v && !KNOWN.has(k.toLowerCase()));

  const sideName = side === 'front' ? tr.common.front : tr.common.back_side;

  return (
    <HeroScreen
      title={student.studentId}
      back
      right={<SettingsButton onBrand />}
      refreshing={refreshing}
      onRefresh={() => {
        setRefreshing(true);
        setCardStamp(String(Date.now()));
        void load();
      }}
      hero={
        /* ---- Photo and name ---- */
        <View style={styles.head}>
          <View>
            <StudentPhoto student={student} width={108} radius={18} />
            {upload && (
              <View style={styles.uploading}>
                <ActivityIndicator color="#fff" />
                <Text style={{ color: '#fff', fontWeight: '600' }}>{Math.round(upload.progress * 100)}%</Text>
              </View>
            )}
          </View>
          <View style={{ flex: 1 }}>
            <Text style={[styles.nameKh, { color: t.onBrand }]}>{student.nameKh}</Text>
            <Text style={[styles.nameEn, { color: t.onBrandSoft }]}>{student.nameEn}</Text>
            <View style={styles.badges}>
              {!student.hasPhoto && <Badge label={tr.common.noPhoto} tone="warning" icon="camera-outline" />}
              <Badge
                label={student.printedAt ? tr.common.printed : tr.common.notPrinted}
                tone="onBrand"
                icon={student.printedAt ? 'checkmark' : undefined}
              />
              {student.rfidUid && <Badge label={tr.common.rfid} tone="onBrand" icon="radio-outline" />}
              {expired && <Badge label={tr.common.expired} tone="danger" icon="time-outline" />}
            </View>
          </View>
        </View>
      }>
      <View style={{ gap: 10 }}>
        <View style={styles.actions}>
          <Button
            title={student.hasPhoto ? tr.student.retake : tr.student.take}
            icon="camera"
            onPress={() => confirmPhoto('camera')}
            busy={!!upload}
            style={{ flex: 1 }}
          />
          <Button title={tr.student.gallery} icon="images-outline" kind="secondary" onPress={() => confirmPhoto('library')} disabled={!!upload} />
        </View>
        <Text style={[styles.tip, { color: t.textMuted }]}>{tr.student.tip(student.studentId)}</Text>
      </View>

      {/* ---- Card preview, drawn by Card Studio with the design in use ---- */}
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
      <CardPreview source={cardSource(pairing, student.studentId, side, cardStamp)} label={tr.student.sideOfCard(sideName)} />
      <PrintButtons side={side} printing={printing} disabled={!!upload} onPrint={confirmPrint} />

      {/* ---- Status ---- */}
      <View style={styles.block}>
        <SectionTitle>{tr.student.status}</SectionTitle>
        <StatusLine
          ok={!!student.printedAt}
          icon="print-outline"
          text={student.printedAt ? tr.common.printedOn(formatDateTime(student.printedAt, tr.months)) : tr.student.notPrintedYet}
        />
        <StatusLine
          ok={!!student.rfidUid}
          icon="radio-outline"
          text={student.rfidUid ? tr.common.rfidCard(student.rfidUid) : tr.student.noRfidSaved}
        />
        {valid && (
          <StatusLine ok={!expired} icon="calendar-outline" text={expired ? tr.common.expiredOn(student.validUntil) : tr.common.validUntil(student.validUntil)} />
        )}
      </View>

      {/* ---- Details ---- */}
      <View>
        <SectionTitle>{tr.student.details}</SectionTitle>
        <Row label={tr.student.nameKh} value={student.nameKh} />
        <Row label={tr.student.nameEn} value={student.nameEn} />
        <Row label={tr.student.gender} value={student.gender} />
        <Row label={tr.student.dateOfBirth} value={student.dateOfBirthKh ? `${student.dateOfBirth}  ·  ${student.dateOfBirthKh}` : student.dateOfBirth} />
        <Row label={tr.student.faculty} value={student.faculty} />
        <Row label={tr.student.level} value={student.level} />
        <Row label={tr.student.generation} value={student.generation} />
        <Row label={tr.student.validUntil} value={student.validUntil} />
        {extra.map(([k, v]) => (
          <Row key={k} label={k} value={v} />
        ))}
      </View>
    </HeroScreen>
  );
}

function StatusLine({ ok, icon, text }: { ok: boolean; icon: React.ComponentProps<typeof Ionicons>['name']; text: string }) {
  const t = useTheme();
  return (
    <View style={styles.status}>
      <View style={[styles.statusIcon, { backgroundColor: ok ? t.successSoft : t.surfaceAlt }]}>
        <Ionicons name={icon} size={18} color={ok ? t.success : t.textMuted} />
      </View>
      <Text style={{ color: ok ? t.text : t.textSoft, flex: 1, fontSize: 15, lineHeight: 24 }}>{text}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  head: { flexDirection: 'row', gap: 18, alignItems: 'center' },
  nameKh: { fontSize: 22, lineHeight: 34, fontWeight: '700' },
  nameEn: { fontSize: 14, lineHeight: 22, textTransform: 'uppercase' },
  badges: { flexDirection: 'row', flexWrap: 'wrap', gap: 6, marginTop: 10 },
  uploading: {
    position: 'absolute', top: 0, left: 0, right: 0, bottom: 0,
    backgroundColor: 'rgba(0,0,0,0.5)',
    borderRadius: 18,
    alignItems: 'center',
    justifyContent: 'center',
    gap: 6,
  },
  actions: { flexDirection: 'row', gap: 10 },
  tip: { fontSize: 13, lineHeight: 21, marginHorizontal: 4 },
  block: { gap: 10 },
  status: { flexDirection: 'row', gap: 12, alignItems: 'center' },
  statusIcon: { width: 40, height: 40, borderRadius: 12, alignItems: 'center', justifyContent: 'center' },
});
