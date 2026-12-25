import * as Haptics from 'expo-haptics';
import { Tabs } from 'expo-router';
import { Platform, StyleSheet, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { TabIcon, useReduceMotion } from '@/components/TabIcon';
import { fontFor } from '@/components/Text';
import type { IconName } from '@/components/ui';
import { useT } from '@/lib/i18n';
import { useTheme } from '@/lib/theme';

/** Height of the bottom menu without the phone's own bottom bar. */
const BAR_HEIGHT = 66;

/** Bottom menu icons: outline when unselected, filled when selected. */
const ICONS: Record<string, [IconName, IconName]> = {
  index: ['home-outline', 'home'],
  students: ['people-outline', 'people'],
  print: ['print-outline', 'print'],
  scan: ['scan-outline', 'scan'],
  history: ['time-outline', 'time'],
};

export default function TabsLayout() {
  const t = useTheme();
  const tr = useT();
  const reduceMotion = useReduceMotion();
  const insets = useSafeAreaInsets();
  return (
    <Tabs
      screenOptions={({ route, navigation }) => ({
        tabBarActiveTintColor: t.accent,
        tabBarInactiveTintColor: t.textMuted,
        // Floats over the page with rounded corners; the screens leave room for it (useBottomSpace).
        tabBarStyle: {
          position: 'absolute',
          height: BAR_HEIGHT + insets.bottom,
          paddingTop: 8,
          backgroundColor: 'transparent',
          borderTopWidth: 0,
          elevation: 0,
        },
        tabBarBackground: () => (
          <View
            style={[
              StyleSheet.absoluteFill,
              styles.bar,
              { backgroundColor: t.surface },
              t.dark ? { borderColor: t.border, borderTopWidth: StyleSheet.hairlineWidth } : styles.barShadow,
            ]}
          />
        ),
        tabBarLabelStyle: { fontFamily: fontFor('500'), fontSize: 11, lineHeight: 18, marginTop: 2 },
        tabBarHideOnKeyboard: true,
        tabBarIcon: ({ focused, color, size }) => {
          const [icon, activeIcon] = ICONS[route.name] ?? ['ellipse-outline', 'ellipse'];
          // The selected tab of this menu (not isFocused(): that also turns false under Settings and would replay the pop).
          const state = navigation.getState();
          const selected = state.routes[state.index]?.key === route.key;
          return (
            <TabIcon
              icon={icon}
              activeIcon={activeIcon}
              focused={focused}
              selected={selected}
              color={color}
              size={size}
            />
          );
        },
        // Screens slide a little toward the chosen tab.
        animation: reduceMotion ? 'none' : 'shift',
        headerShown: false,
        sceneStyle: { backgroundColor: t.background },
      })}
      screenListeners={{
        tabPress: () => {
          if (Platform.OS !== 'web') void Haptics.selectionAsync();
        },
      }}>
      <Tabs.Screen name="index" options={{ title: tr.nav.home }} />
      <Tabs.Screen name="students" options={{ title: tr.nav.students }} />
      <Tabs.Screen name="scan" options={{ title: tr.nav.checkCard, tabBarLabel: tr.scan.check }} />
      {/* Prints the student(s) selected in Card Studio on the PC. */}
      <Tabs.Screen name="print" options={{ title: tr.nav.print }} />
      <Tabs.Screen name="history" options={{ title: tr.nav.printed }} />
    </Tabs>
  );
}

const styles = StyleSheet.create({
  bar: { borderTopLeftRadius: 26, borderTopRightRadius: 26 },
  barShadow: { boxShadow: '0px -6px 20px rgba(31,32,54,0.08)' },
});
