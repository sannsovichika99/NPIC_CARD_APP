import Ionicons from '@expo/vector-icons/Ionicons';
import * as Haptics from 'expo-haptics';
import { BarcodeType } from 'expo-camera';
import { router, useIsFocused } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, KeyboardAvoidingView, Linking, Platform, Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { QrScanner } from '@/components/QrScanner';
import { Badge, Button, StudentPhoto } from '@/components/ui';
import { api, ApiError, CardStatus, LookupResult, PcFindResult } from '@/lib/api';
import { usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { useNfcCardReader } from '@/lib/nfc';
import { formatDateTime, khmerText, parseCardDate, useTheme } from '@/lib/theme';

type Mode = 'check' | 'find';

/** The card QR code, or an NPIC-ID printed as a barcode on the card. */
const CARD_CODES: BarcodeType[] = ['qr', 'code128', 'code39'];

/**
 * Check card: scan the QR code on the card, hold the RFID card to the phone (NFC) or type the ID, and see whose card it is
 * and whether it is valid, expired, reported lost… The PC shows every check on its Card Check view.
 * Find on PC: scan the card QR code, hold the RFID card to the phone (NFC) or type an NPIC-ID, and Card Studio shows
 * the Student Dashboard on the PC with that student found, as if the card was tapped on the PC's USB reader. With "Filter by
 * phone scan" ticked in the PC's SQL Data Filter, the whole of Card Studio shows only that student instead.
 */
export default function CheckCardScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const focused = useIsFocused(); // the camera only runs while this tab is shown
  const [mode, setMode] = useState<Mode>('check');
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<LookupResult | null>(null);
  const [found, setFound] = useState<PcFindResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [typed, setTyped] = useState('');

  const showing = busy || !!result || !!found || !!error;

  const nfc = useNfcCardReader(focused && !showing, tr.scan.nfcAlert, (uid) =>
    mode === 'find' ? findOnPc(uid, 'nfc') : lookup(uid, 'nfc'),
  );

  async function lookup(code: string, kind: 'qr' | 'nfc' | 'typed') {
    if (!code.trim()) return;
    setBusy(true);
    setError(null);
    try {
      const r = await api.lookup(pairing, code.trim(), kind);
      if (kind === 'nfc' && !r.status) throw new ApiError(tr.scan.updatePcCheck, 0); // an older PC takes the chip number for an ID
      setResult(r);
      const ok = r.status ? r.status === 'valid' : r.found;
      void Haptics.notificationAsync(ok ? Haptics.NotificationFeedbackType.Success : Haptics.NotificationFeedbackType.Warning);
    } catch (e) {
      setResult(null);
      setError((e as ApiError).message);
    } finally {
      setBusy(false);
    }
  }

  async function findOnPc(code: string, kind: 'qr' | 'nfc' | 'typed') {
    if (!code.trim()) return;
    setBusy(true);
    setError(null);
    try {
      const r = await api.findOnPc(pairing, code.trim(), kind);
      setFound(r);
      void Haptics.notificationAsync(r.found ? Haptics.NotificationFeedbackType.Success : Haptics.NotificationFeedbackType.Warning);
    } catch (e) {
      const err = e as ApiError;
      setFound(null);
      setError(err.status === 404 ? tr.scan.updatePc : err.message);
      void Haptics.notificationAsync(Haptics.NotificationFeedbackType.Error);
    } finally {
      setBusy(false);
    }
  }

  function scanNext() {
    setResult(null);
    setFound(null);
    setError(null);
    setTyped('');
  }

  function submit(code: string, scanned: boolean) {
    if (mode === 'find') void findOnPc(code, scanned ? 'qr' : 'typed');
    else void lookup(code, scanned ? 'qr' : 'typed');
  }

  function openNfcSettings() {
    if (Platform.OS === 'android') Linking.sendIntent('android.settings.NFC_SETTINGS').catch(() => Linking.openSettings());
    else void Linking.openSettings();
    setTimeout(nfc.refresh, 1500);
  }

  return (
    <KeyboardAvoidingView style={{ flex: 1 }} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
      <View style={{ flex: 1 }}>
        {focused ? (
          <QrScanner
            key={mode}
            onScan={(code) => submit(code, true)}
            paused={showing}
            hint={mode === 'find' ? tr.scan.findHint : tr.scan.hint}
            barcodeTypes={CARD_CODES}
          />
        ) : (
          <View style={{ flex: 1, backgroundColor: '#000' }} />
        )}

        {!showing && (
          <View style={[styles.modes, { backgroundColor: t.surface, borderColor: t.border }]}>
            {(['check', 'find'] as const).map((m) => {
              const on = m === mode;
              return (
                <Pressable
                  key={m}
                  accessibilityRole="tab"
                  accessibilityState={{ selected: on }}
                  onPress={() => {
                    if (on) return;
                    void Haptics.selectionAsync();
                    setMode(m);
                  }}
                  style={[styles.mode, on && { backgroundColor: t.accent }]}>
                  <Ionicons
                    name={m === 'find' ? 'desktop-outline' : 'shield-checkmark-outline'}
                    size={16}
                    color={on ? t.onAccent : t.textSoft}
                  />
                  <Text style={{ color: on ? t.onAccent : t.textSoft, fontWeight: '600', fontSize: 14 }}>
                    {m === 'find' ? tr.scan.modeFind : tr.scan.modeCheck}
                  </Text>
                </Pressable>
              );
            })}
          </View>
        )}

        {!showing && (
          <View style={styles.bottom}>
            {nfc.state === 'ready' && (
              <View style={[styles.nfcBar, { backgroundColor: t.surface, borderColor: t.border }]}>
                <Ionicons name="radio-outline" size={20} color={t.accent} />
                {Platform.OS === 'ios' ? (
                  <Button title={tr.scan.nfcRead} kind="ghost" onPress={nfc.readOnce} style={{ minHeight: 36, flex: 1 }} />
                ) : (
                  <Text style={{ color: t.text, flex: 1, fontSize: 14 }}>{tr.scan.nfcListening}</Text>
                )}
              </View>
            )}
            {nfc.state === 'off' && (
              <View style={[styles.nfcBar, { backgroundColor: t.surface, borderColor: t.border }]}>
                <Ionicons name="radio-outline" size={20} color={t.warning} />
                <Text style={{ color: t.text, flex: 1, fontSize: 14 }}>{tr.scan.nfcOff}</Text>
                <Button title={tr.scan.nfcSettings} kind="secondary" onPress={openNfcSettings} style={{ minHeight: 36 }} />
              </View>
            )}
            <View style={[styles.typeBar, { backgroundColor: t.surface, borderColor: t.border }]}>
              <TextInput
                value={typed}
                onChangeText={setTyped}
                placeholder={mode === 'find' ? tr.scan.findTypeId : tr.scan.typeId}
                placeholderTextColor={t.textMuted}
                autoCapitalize="characters"
                autoCorrect={false}
                returnKeyType="search"
                onSubmitEditing={() => submit(typed, false)}
                style={[styles.typeInput, { color: t.text }]}
              />
              <Button
                title={mode === 'find' ? tr.scan.find : tr.scan.check}
                onPress={() => submit(typed, false)}
                style={{ minHeight: 40 }}
              />
            </View>
          </View>
        )}

        {showing && (
          <View style={[styles.sheet, { backgroundColor: t.surface }]}>
            {busy ? (
              <View style={styles.inline}>
                <ActivityIndicator color={t.accent} />
                <Text style={{ color: t.text, fontSize: 16 }}>{mode === 'find' ? tr.scan.finding : tr.scan.checking}</Text>
              </View>
            ) : error ? (
              <Text style={{ color: t.danger, fontSize: 15, lineHeight: 21 }}>{error}</Text>
            ) : found ? (
              <FoundView result={found} />
            ) : result ? (
              <ResultView result={result} />
            ) : null}
            {!busy && <Button title={tr.scan.scanNext} icon="scan-outline" kind="secondary" onPress={scanNext} />}
          </View>
        )}
      </View>
    </KeyboardAvoidingView>
  );
}

const VERDICTS: Record<CardStatus, { tone: 'success' | 'warning' | 'danger'; icon: keyof typeof Ionicons.glyphMap }> = {
  valid: { tone: 'success', icon: 'checkmark-circle' },
  checkRfid: { tone: 'warning', icon: 'alert-circle' },
  notInList: { tone: 'warning', icon: 'alert-circle' },
  expired: { tone: 'danger', icon: 'close-circle' },
  blocked: { tone: 'danger', icon: 'close-circle' },
  replaced: { tone: 'danger', icon: 'close-circle' },
  unknown: { tone: 'danger', icon: 'help-circle' },
};

/** The verdict in one line, big enough to read at a glance. */
function Verdict({ status }: { status: CardStatus }) {
  const t = useTheme();
  const tr = useT();
  const { tone, icon } = VERDICTS[status];
  const [bg, fg] = { success: [t.successSoft, t.success], warning: [t.warningSoft, t.warning], danger: [t.dangerSoft, t.danger] }[tone];
  return (
    <View style={[styles.verdict, { backgroundColor: bg }]}>
      <Ionicons name={icon} size={28} color={fg} />
      <Text style={{ color: fg, fontSize: 19, fontWeight: '700', flex: 1 }}>{tr.scan.verdict[status]}</Text>
    </View>
  );
}

function ResultView({ result }: { result: LookupResult }) {
  const t = useTheme();
  const tr = useT();
  const s = result.student;

  if (s) {
    const valid = parseCardDate(s.validUntil);
    const expired = valid ? valid.getTime() < Date.now() : false;
    return (
      <View style={{ gap: 12 }}>
        {result.status && <Verdict status={result.status} />}
        {result.status === 'checkRfid' && (
          <Text style={{ color: t.text, fontSize: 15, lineHeight: 21 }}>{tr.scan.checkRfidText}</Text>
        )}
        <View style={styles.inline}>
          <StudentPhoto student={s} width={72} />
          <View style={{ flex: 1, gap: 2 }}>
            <Text style={[styles.name, khmerText, { color: t.text }]}>{s.nameKh}</Text>
            <Text style={{ color: t.textSoft }}>{s.nameEn}</Text>
            <Text style={{ color: t.accent, fontWeight: '700' }}>{s.studentId}</Text>
            <Text style={{ color: t.textSoft }} numberOfLines={1}>
              {[s.faculty, s.level].filter(Boolean).join(' · ')}
            </Text>
          </View>
        </View>
        <View style={styles.badges}>
          {expired ? (
            <Badge label={tr.common.expiredOn(s.validUntil)} tone="danger" icon="close-circle-outline" />
          ) : valid ? (
            <Badge label={tr.common.validUntil(s.validUntil)} tone="success" icon="checkmark-circle-outline" />
          ) : null}
          {s.printedAt ? (
            <Badge label={tr.common.printedOn(formatDateTime(s.printedAt, tr.months))} tone="success" icon="print-outline" />
          ) : (
            <Badge label={tr.scan.noPrintInHistory} tone="warning" icon="print-outline" />
          )}
          {s.rfidUid ? <Badge label={`${tr.common.rfid} ${s.rfidUid}`} tone="accent" icon="radio-outline" /> : <Badge label={tr.common.noRfidCard} />}
        </View>
        <Button
          title={tr.scan.openStudent}
          icon="person-outline"
          onPress={() => router.push({ pathname: '/student/[id]', params: { id: s.studentId } })}
        />
      </View>
    );
  }

  const old = result.oldCard;
  if (old && (result.status === 'blocked' || result.status === 'replaced')) {
    return (
      <View style={{ gap: 12 }}>
        <Verdict status={result.status} />
        <View style={{ gap: 2 }}>
          <Text style={[styles.name, khmerText, { color: t.text }]}>{old.nameKh}</Text>
          <Text style={{ color: t.textSoft }}>{old.nameEn}</Text>
          <Text style={{ color: t.accent, fontWeight: '700' }}>{old.studentId}</Text>
        </View>
        <Text style={{ color: t.text, fontSize: 15, lineHeight: 22 }}>
          {(result.status === 'blocked' ? tr.scan.lostText : tr.scan.replacedText)(old.rfidUid ?? result.code, old.since ?? '')}
        </Text>
      </View>
    );
  }

  const h = result.history;
  return (
    <View style={{ gap: 8 }}>
      <View style={styles.inline}>
        <Ionicons name={h ? 'information-circle-outline' : 'help-circle-outline'} size={28} color={h ? t.warning : t.danger} />
        <Text style={{ color: t.text, fontSize: 17, fontWeight: '700', flex: 1 }}>
          {h ? tr.scan.notInList : tr.scan.unknownCard}
        </Text>
      </View>
      {h ? (
        <Text style={{ color: t.textSoft, fontSize: 15, lineHeight: 22 }}>
          <Text style={[khmerText, { color: t.text }]}>{h.nameKh}</Text>
          {h.printedAt
            ? tr.scan.historyText(h.nameEn, h.studentId, formatDateTime(h.printedAt, tr.months), h.rfidUid)
            : tr.scan.savedCardText(h.nameEn, h.studentId, h.rfidUid)}
        </Text>
      ) : (
        <Text style={{ color: t.textSoft, fontSize: 15, lineHeight: 22 }}>
          {tr.scan.noMatch(result.code)}
        </Text>
      )}
    </View>
  );
}

/** What the PC's Student Dashboard found for the card scanned in Find on PC. */
function FoundView({ result }: { result: PcFindResult }) {
  const t = useTheme();
  const tr = useT();
  const title = !result.found
    ? tr.scan.notFoundOnPc
    : result.filtered
      ? tr.scan.filteredOnPc
      : result.inList
        ? tr.scan.shownOnPc
        : tr.scan.notInPcList;
  const tone = !result.found ? t.danger : result.inList ? t.success : t.warning;
  const icon = !result.found ? 'close-circle-outline' : result.inList ? 'desktop-outline' : 'information-circle-outline';
  const s = result.student;

  return (
    <View style={{ gap: 12 }}>
      <View style={styles.inline}>
        <Ionicons name={icon} size={26} color={tone} />
        <Text style={{ color: t.text, fontSize: 17, fontWeight: '700', flex: 1 }}>{title}</Text>
      </View>
      {result.found ? (
        <View style={styles.inline}>
          {s && <StudentPhoto student={s} width={64} />}
          <View style={{ flex: 1, gap: 2 }}>
            {!!result.nameKh && <Text style={[styles.name, khmerText, { color: t.text }]}>{result.nameKh}</Text>}
            {!!result.nameEn && <Text style={{ color: t.textSoft }}>{result.nameEn}</Text>}
            <Text style={{ color: t.accent, fontWeight: '700' }}>{result.studentId}</Text>
            {s && (
              <Text style={{ color: t.textSoft }} numberOfLines={1}>
                {[s.faculty, s.level].filter(Boolean).join(' · ')}
              </Text>
            )}
          </View>
        </View>
      ) : (
        <Text style={{ color: t.textSoft, fontSize: 15, lineHeight: 22 }} numberOfLines={4}>
          {result.message}
        </Text>
      )}
      <View style={styles.badges}>
        {result.kind === 'nfc' && <Badge label={tr.scan.rfidChip(result.code)} tone="accent" icon="radio-outline" />}
        {result.rfidUid ? <Badge label={tr.common.rfidCard(result.rfidUid)} tone="success" icon="card-outline" /> : null}
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  modes: {
    position: 'absolute',
    top: 12,
    alignSelf: 'center',
    flexDirection: 'row',
    borderRadius: 22,
    borderWidth: 1,
    padding: 3,
    gap: 2,
  },
  mode: { flexDirection: 'row', alignItems: 'center', gap: 6, borderRadius: 19, paddingHorizontal: 14, paddingVertical: 8 },
  bottom: { position: 'absolute', left: 12, right: 12, bottom: 16, gap: 8 },
  nfcBar: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 10,
    borderRadius: 20,
    borderWidth: 1,
    paddingHorizontal: 14,
    paddingVertical: 6,
    minHeight: 44,
  },
  typeBar: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
    borderRadius: 26,
    borderWidth: 1,
    paddingLeft: 16,
    padding: 4,
  },
  typeInput: { flex: 1, fontSize: 16, paddingVertical: 10 },
  sheet: { position: 'absolute', left: 12, right: 12, bottom: 16, borderRadius: 20, padding: 16, gap: 14 },
  inline: { flexDirection: 'row', gap: 12, alignItems: 'center' },
  verdict: { flexDirection: 'row', gap: 10, alignItems: 'center', borderRadius: 14, paddingHorizontal: 14, paddingVertical: 10 },
  name: { fontSize: 19, fontWeight: '700' },
  badges: { flexDirection: 'row', flexWrap: 'wrap', gap: 6 },
});
