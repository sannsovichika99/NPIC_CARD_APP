import { useFonts } from 'expo-font';
import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { ActivityIndicator, View } from 'react-native';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { APP_FONTS, fontFor } from '@/components/Text';
import { ConnectionProvider, useConnection } from '@/lib/connection';
import { useT } from '@/lib/i18n';
import { SettingsProvider, useSettings } from '@/lib/settings';
import { useTheme } from '@/lib/theme';

export default function RootLayout() {
  return (
    <SafeAreaProvider>
      <SettingsProvider>
        <ConnectionProvider>
          <RootStack />
        </ConnectionProvider>
      </SettingsProvider>
    </SafeAreaProvider>
  );
}

function RootStack() {
  const { loading, pairing } = useConnection();
  const { loading: settingsLoading } = useSettings();
  const [fontsLoaded, fontError] = useFonts(APP_FONTS); // on an error the phone's own font is used
  const t = useTheme();
  const tr = useT();

  if (loading || settingsLoading || (!fontsLoaded && !fontError)) {
    return (
      <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center', backgroundColor: t.background }}>
        <ActivityIndicator color={t.accent} />
      </View>
    );
  }

  const paired = !!pairing;
  return (
    <>
      <StatusBar style={t.dark ? 'light' : 'dark'} />
      <Stack
        screenOptions={{
          headerStyle: { backgroundColor: t.surface },
          headerTintColor: t.accent,
          headerTitleStyle: { color: t.text, fontFamily: fontFor('600') },
          headerShadowVisible: false,
          contentStyle: { backgroundColor: t.background },
        }}>
        {/* Paired with a PC: the app itself. */}
        <Stack.Protected guard={paired}>
          <Stack.Screen name="(tabs)" options={{ headerShown: false }} />
          <Stack.Screen name="student/[id]" options={{ headerShown: false }} />
          {/* Opened from Home; Print Back from the Print tab too. */}
          <Stack.Screen name="print-back" options={{ headerShown: false }} />
          <Stack.Screen name="pc" options={{ headerShown: false }} />
        </Stack.Protected>

        {/* Not paired yet: connect to Card Studio on the PC. */}
        <Stack.Protected guard={!paired}>
          <Stack.Screen name="connect" options={{ headerShown: false }} />
          <Stack.Screen name="scan-pair" options={{ title: tr.nav.scanPcQr, presentation: 'modal' }} />
        </Stack.Protected>

        {/* npiccard://pair?… opened from the phone's own camera app: works paired or not (pairs with another PC). */}
        <Stack.Screen name="pair" options={{ title: tr.nav.connecting, presentation: 'modal' }} />

        {/* Language, dark mode and theme color: reachable paired (tab headers) or not (Connect screen). */}
        <Stack.Screen name="settings" options={{ headerShown: false }} />
      </Stack>
    </>
  );
}
