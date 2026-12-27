import Ionicons from '@expo/vector-icons/Ionicons';
import { BarcodeScanningResult, BarcodeType, CameraView, useCameraPermissions } from 'expo-camera';
import * as Haptics from 'expo-haptics';
import { useRef } from 'react';
import { Linking, StyleSheet, View } from 'react-native';
import { Text } from './Text';
import { Button, EmptyState } from './ui';
import { isNewScan, SeenCodes } from '@/lib/card-scan';
import { useT } from '@/lib/i18n';
import { useTheme } from '@/lib/theme';

const QR_ONLY: BarcodeType[] = ['qr'];

/**
 * Camera that reads QR codes (or the `barcodeTypes` given, e.g. an NPIC-ID printed as a Code 128 barcode). `onScan` gets
 * each code once; while `paused` (e.g. a card is looked up) nothing new is reported, so one card is not looked up ten times.
 * With `isCurrent`, the camera goes on while a result is shown and reports the next card, not the one shown.
 */
export function QrScanner({
  onScan,
  paused,
  isCurrent,
  hint,
  barcodeTypes = QR_ONLY,
  bottomInset = 0,
}: {
  onScan: (data: string) => void;
  paused?: boolean;
  /** Given while a card is looked up or its result is shown: whether a code belongs to that card. */
  isCurrent?: (data: string) => boolean;
  hint: string;
  barcodeTypes?: BarcodeType[];
  /** Height covered by a panel over the bottom of the camera: the frame is centered in what is left. */
  bottomInset?: number;
}) {
  const t = useTheme();
  const tr = useT();
  const [permission, requestPermission] = useCameraPermissions();
  const seen = useRef<SeenCodes>(new Map());

  if (!permission) return <View style={{ flex: 1, backgroundColor: '#000' }} />;

  if (!permission.granted) {
    return (
      <View style={{ flex: 1, justifyContent: 'center', paddingBottom: bottomInset, backgroundColor: t.background }}>
        <EmptyState
          icon="camera-outline"
          title={tr.camera.needed}
          text={tr.camera.neededText}
          action={
            permission.canAskAgain ? (
              <Button title={tr.camera.allow} icon="camera-outline" onPress={requestPermission} />
            ) : (
              <Button title={tr.camera.openSettings} icon="settings-outline" onPress={() => Linking.openSettings()} />
            )
          }
        />
      </View>
    );
  }

  function handle(result: BarcodeScanningResult) {
    if (!result.data || !isNewScan(seen.current, result.data, Date.now(), { paused, isCurrent })) return;
    void Haptics.impactAsync(Haptics.ImpactFeedbackStyle.Medium);
    onScan(result.data);
  }

  return (
    <View style={{ flex: 1, backgroundColor: '#000' }}>
      <CameraView
        style={StyleSheet.absoluteFill}
        facing="back"
        barcodeScannerSettings={{ barcodeTypes }}
        onBarcodeScanned={paused && !isCurrent ? undefined : handle}
      />
      <View pointerEvents="none" style={[styles.overlay, { paddingBottom: bottomInset }]}>
        <View style={[styles.frame, { opacity: paused ? 0.35 : 1 }]}>
          <View style={[styles.corner, { top: 0, left: 0, borderTopWidth: 4, borderLeftWidth: 4, borderTopLeftRadius: 26 }]} />
          <View style={[styles.corner, { top: 0, right: 0, borderTopWidth: 4, borderRightWidth: 4, borderTopRightRadius: 26 }]} />
          <View style={[styles.corner, { bottom: 0, left: 0, borderBottomWidth: 4, borderLeftWidth: 4, borderBottomLeftRadius: 26 }]} />
          <View style={[styles.corner, { bottom: 0, right: 0, borderBottomWidth: 4, borderRightWidth: 4, borderBottomRightRadius: 26 }]} />
        </View>
        <View style={styles.hint}>
          <Ionicons name="qr-code-outline" size={16} color="#fff" />
          <Text style={styles.hintText}>{hint}</Text>
        </View>
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  overlay: { position: 'absolute', top: 0, left: 0, right: 0, bottom: 0, alignItems: 'center', justifyContent: 'center', gap: 24 },
  frame: { width: 220, height: 220 },
  corner: { position: 'absolute', width: 52, height: 52, borderColor: '#fff' },
  hint: {
    flexDirection: 'row',
    gap: 8,
    alignItems: 'center',
    backgroundColor: 'rgba(0,0,0,0.55)',
    paddingHorizontal: 14,
    paddingVertical: 8,
    borderRadius: 18,
    maxWidth: '85%',
  },
  hintText: { color: '#fff', fontSize: 14, lineHeight: 22, flexShrink: 1 },
});
