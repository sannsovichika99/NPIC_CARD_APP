import Ionicons from '@expo/vector-icons/Ionicons';
import * as Haptics from 'expo-haptics';
import { BarcodeType } from 'expo-camera';
import { router, useIsFocused } from 'expo-router';
import { useRef, useState } from 'react';
import { ActivityIndicator, KeyboardAvoidingView, Linking, Platform, ScrollView, StyleSheet, View } from 'react-native';
import { BrandBar, LightStatusBar, Segmented, SettingsButton, useBottomSpace } from '@/components/layout';
import { QrScanner } from '@/components/QrScanner';
import { Text, TextInput } from '@/components/Text';
import { Badge, Button, StudentPhoto } from '@/components/ui';
import { api, ApiError, CardStatus, LookupResult, PcFindResult } from '@/lib/api';
import { isSameCard } from '@/lib/card-scan';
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
 * phone scan" ticked in the PC's SQL Data Filter, the whole of Card Studio shows only that student instead. With Global
 * Search by Phone Scan on (Settings & Help on the PC), a card scanned in either mode opens Find Student there. With Select by
 * phone scan ticked on the PC's RFID tab, it selects the student there, ready for the card on the USB reader.
 * Auto scan: the camera and NFC go on while a result is shown, and a changed card is scanned without a tap.
 */
export default function CheckCardScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const focused = useIsFocused(); // the camera only runs while this tab is shown
  const bottom = useBottomSpace();
  const [panelHeight, setPanelHeight] = useState(0); // the scan frame is centered above the panel
  const [mode, setMode] = useState<Mode>('check');
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState<LookupResult | null>(null);
  const [found, setFound] = useState<PcFindResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [typed, setTyped] = useState('');
  const [current, setCurrent] = useState(''); // the code looked up last: its result (or error) is shown
  const working = useRef(false); // at once, unlike busy: a QR code and an NFC chip can be read in the same moment

  const showing = busy || !!result || !!found || !!error;

  const nfc = useNfcCardReader(focused && !busy, tr.scan.nfcAlert, (uid) => {
    if (working.current || (showing && uid === current)) return false; // the card shown is still at the phone
    void (mode === 'find' ? findOnPc(uid, 'nfc') : lookup(uid, 'nfc'));
    return true;
  });

  /** A code of the card being looked up or shown, so it is not scanned again. */
  function isCurrentCard(code: string) {
    const id = result?.student?.studentId ?? result?.oldCard?.studentId ?? result?.history?.studentId ?? found?.studentId;
    return isSameCard(code, current, id);
  }

  async function lookup(code: string, kind: 'qr' | 'nfc' | 'typed') {
    if (!code.trim() || working.current) return;
    working.current = true;
    setCurrent(code.trim());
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
      working.current = false;
      setBusy(false);
    }
  }

  async function findOnPc(code: string, kind: 'qr' | 'nfc' | 'typed') {
    if (!code.trim() || working.current) return;
    working.current = true;
    setCurrent(code.trim());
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
      working.current = false;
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
    <KeyboardAvoidingView style={{ flex: 1, backgroundColor: t.brand }} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
      <LightStatusBar />
      <BrandBar title={tr.nav.checkCard} right={<SettingsButton onBrand />} />
      <Segmented
        onBrand
        items={[
          { key: 'check', label: tr.scan.modeCheck, icon: 'shield-checkmark-outline' },
          { key: 'find', label: tr.scan.modeFind, icon: 'desktop-outline' },
        ]}
        value={mode}
        onChange={(m) => {
          if (busy) return;
          void Haptics.selectionAsync();
          scanNext(); // a result belongs to the mode it was scanned in
          setMode(m);
        }}
        style={styles.modes}
      />

      <View style={styles.stage}>
        {focused ? (
          <QrScanner
            key={mode}
            onScan={(code) => submit(code, true)}
            paused={busy}
            isCurrent={showing ? isCurrentCard : undefined}
            hint={showing ? tr.scan.nextHint : mode === 'find' ? tr.scan.findHint : tr.scan.hint}
            barcodeTypes={CARD_CODES}
            bottomInset={panelHeight}
          />
        ) : (
          <View style={{ flex: 1, backgroundColor: '#000' }} />
        )}

        <View
          onLayout={(e) => !busy && setPanelHeight(e.nativeEvent.layout.height)}
          style={[styles.panel, { backgroundColor: t.surface }]}>
          <ScrollView
            keyboardShouldPersistTaps="handled"
            alwaysBounceVertical={false}
            contentContainerStyle={[styles.panelContent, { paddingBottom: bottom + 18 }]}>
            {showing ? (
              <>
                {busy ? (
                  <View style={styles.inline}>
                    <ActivityIndicator color={t.accent} />
                    <Text style={{ color: t.text, fontSize: 16, lineHeight: 26 }}>{mode === 'find' ? tr.scan.finding : tr.scan.checking}</Text>
                  </View>
                ) : error ? (
                  <Text style={{ color: t.danger, fontSize: 15, lineHeight: 23 }}>{error}</Text>
                ) : found ? (
                  <FoundView result={found} />
                ) : result ? (
                  <ResultView result={result} />
                ) : null}
                {!busy && <Button title={tr.scan.scanNext} icon="scan-outline" kind="secondary" onPress={scanNext} />}
              </>
            ) : (
              <>
                {nfc.state === 'ready' && (
                  <View style={styles.inline}>
                    <View style={[styles.nfcIcon, { backgroundColor: t.accentSoft }]}>
                      <Ionicons name="radio-outline" size={20} color={t.accent} />
                    </View>
                    {Platform.OS === 'ios' ? (
                      <Button title={tr.scan.nfcRead} kind="secondary" onPress={nfc.readOnce} style={{ minHeight: 44, flex: 1 }} />
                    ) : (
                      <Text style={{ color: t.text, flex: 1, lineHeight: 22 }}>{tr.scan.nfcListening}</Text>
                    )}
                  </View>
                )}
                {nfc.state === 'off' && (
                  <View style={styles.inline}>
                    <View style={[styles.nfcIcon, { backgroundColor: t.warningSoft }]}>
                      <Ionicons name="radio-outline" size={20} color={t.warning} />
                    </View>
                    <Text style={{ color: t.text, flex: 1, lineHeight: 22 }}>{tr.scan.nfcOff}</Text>
                    <Button title={tr.scan.nfcSettings} kind="secondary" onPress={openNfcSettings} style={{ minHeight: 44 }} />
                  </View>
                )}
                <View style={[styles.typeBar, { backgroundColor: t.surfaceAlt }]}>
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
                    style={{ minHeight: 46 }}
                  />
                </View>
              </>
            )}
          </ScrollView>
        </View>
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
    : result.selected
      ? tr.scan.selectedOnPc
    : result.filtered
      ? tr.scan.filteredOnPc
      : result.searched
        ? result.inList
          ? tr.scan.searchedOnPc
          : tr.scan.notInList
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
  modes: { marginHorizontal: 22, marginTop: 2, marginBottom: 16 },
  stage: { flex: 1, overflow: 'hidden', borderTopLeftRadius: 28, borderTopRightRadius: 28, backgroundColor: '#000' },
  panel: { position: 'absolute', left: 0, right: 0, bottom: 0, maxHeight: '100%', borderTopLeftRadius: 28, borderTopRightRadius: 28 },
  panelContent: { paddingHorizontal: 20, paddingTop: 20, gap: 14 },
  nfcIcon: { width: 44, height: 44, borderRadius: 14, alignItems: 'center', justifyContent: 'center' },
  typeBar: { flexDirection: 'row', alignItems: 'center', gap: 8, borderRadius: 28, paddingLeft: 18, padding: 5 },
  typeInput: { flex: 1, minWidth: 0, fontSize: 15, paddingVertical: 10 },
  inline: { flexDirection: 'row', gap: 12, alignItems: 'center' },
  verdict: { flexDirection: 'row', gap: 10, alignItems: 'center', borderRadius: 16, paddingHorizontal: 14, paddingVertical: 12 },
  name: { fontSize: 19, fontWeight: '700' },
  badges: { flexDirection: 'row', flexWrap: 'wrap', gap: 6 },
});
