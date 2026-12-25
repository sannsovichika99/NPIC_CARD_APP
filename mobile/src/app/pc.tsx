import Ionicons from '@expo/vector-icons/Ionicons';
import Constants from 'expo-constants';
import { useState } from 'react';
import { Alert, StyleSheet, View } from 'react-native';
import { HeroScreen, SectionTitle, SettingsButton } from '@/components/layout';
import { Text } from '@/components/Text';
import { Button, ConnectionBanner, Row } from '@/components/ui';
import { useConnection, usePairing } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { useTheme } from '@/lib/theme';

/** The paired PC: what Card Studio has loaded, and Forget this PC. */
export default function PcScreen() {
  const t = useTheme();
  const tr = useT();
  const pairing = usePairing();
  const { info, error, refresh, forget } = useConnection();
  const [refreshing, setRefreshing] = useState(false);

  const percent = (n: number) => (info && info.students > 0 ? ` (${Math.round((n / info.students) * 100)}%)` : '');

  return (
    <HeroScreen
      title={tr.home.pc}
      back
      right={<SettingsButton onBrand />}
      refreshing={refreshing}
      onRefresh={async () => {
        setRefreshing(true);
        await refresh();
        setRefreshing(false);
      }}
      hero={
        <View style={styles.pc}>
          <View style={[styles.pcIcon, { backgroundColor: t.brandOverlay }]}>
            <Ionicons name="desktop-outline" size={28} color={t.onBrand} />
          </View>
          <View style={{ flex: 1 }}>
            <Text style={{ color: t.onBrand, fontSize: 20, lineHeight: 30, fontWeight: '700' }} numberOfLines={1}>
              {info?.computer || pairing.pcName}
            </Text>
            <Text style={{ color: t.onBrandSoft, lineHeight: 22 }}>
              {error ? tr.pc.notAnswering : tr.pc.connected(`${pairing.host}:${pairing.port}`)}
            </Text>
          </View>
        </View>
      }>
      <ConnectionBanner />

      {info && (
        <View>
          <SectionTitle>Card Studio</SectionTitle>
          <Row label={tr.pc.version} value={info.version} />
          <Row label={tr.pc.studentList} value={info.source || tr.pc.noList} />
          <Row label={tr.pc.students} value={String(info.students)} />
          <Row label={tr.pc.withPhoto} value={`${info.withPhoto}${percent(info.withPhoto)}`} />
          <Row label={tr.pc.printed} value={`${info.printed}${percent(info.printed)}`} />
          <Row label={tr.pc.rfidCards} value={`${info.withCard}${percent(info.withCard)}`} />
          <Row label={tr.pc.cardDesign} value={info.template} />
          {!info.photoFolderOk && <Text style={{ color: t.warning, marginTop: 10, lineHeight: 22 }}>{tr.pc.photoFolderMissing}</Text>}
        </View>
      )}

      <Button
        title={tr.pc.forget}
        icon="log-out-outline"
        kind="danger"
        onPress={() =>
          Alert.alert(tr.pc.forgetTitle, tr.pc.forgetText, [
            { text: tr.common.cancel, style: 'cancel' },
            { text: tr.pc.forgetConfirm, style: 'destructive', onPress: () => void forget() },
          ])
        }
      />
      <Text style={[styles.footer, { color: t.textMuted }]}>{tr.pc.footer(Constants.expoConfig?.version ?? '')}</Text>
    </HeroScreen>
  );
}

const styles = StyleSheet.create({
  pc: { flexDirection: 'row', alignItems: 'center', gap: 16 },
  pcIcon: { width: 60, height: 60, borderRadius: 18, alignItems: 'center', justifyContent: 'center' },
  footer: { textAlign: 'center', fontSize: 12, lineHeight: 20 },
});
