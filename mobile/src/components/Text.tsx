/**
 * The app's text: Kantumruy Pro, one family for Khmer and Latin. Each weight of a loaded font is its own family name, so
 * `fontWeight` in a style is turned into the matching family here. Use these instead of React Native's Text and TextInput.
 */
import { KantumruyPro_400Regular } from '@expo-google-fonts/kantumruy-pro/400Regular';
import { KantumruyPro_500Medium } from '@expo-google-fonts/kantumruy-pro/500Medium';
import { KantumruyPro_600SemiBold } from '@expo-google-fonts/kantumruy-pro/600SemiBold';
import { KantumruyPro_700Bold } from '@expo-google-fonts/kantumruy-pro/700Bold';
import { createContext, useContext } from 'react';
import { StyleSheet, Text as RNText, TextInput as RNTextInput, TextInputProps, TextProps, TextStyle } from 'react-native';

/** For useFonts() in the root layout. */
export const APP_FONTS = { KantumruyPro_400Regular, KantumruyPro_500Medium, KantumruyPro_600SemiBold, KantumruyPro_700Bold };

export function fontFor(weight?: TextStyle['fontWeight']): keyof typeof APP_FONTS {
  switch (String(weight ?? '400')) {
    case '500':
      return 'KantumruyPro_500Medium';
    case '600':
      return 'KantumruyPro_600SemiBold';
    case '700':
    case '800':
    case '900':
    case 'bold':
      return 'KantumruyPro_700Bold';
    default:
      return 'KantumruyPro_400Regular';
  }
}

/** True inside another Text: a nested Text without a weight keeps its parent's. */
const Nested = createContext(false);

export function Text({ style, children, ...rest }: TextProps) {
  const nested = useContext(Nested);
  const { fontWeight, fontFamily, ...flat } = StyleSheet.flatten(style) ?? {};
  const family = fontFamily ? { fontFamily, fontWeight } : nested && !fontWeight ? null : { fontFamily: fontFor(fontWeight) };
  return (
    <Nested.Provider value={true}>
      <RNText {...rest} style={[flat, family]}>
        {children}
      </RNText>
    </Nested.Provider>
  );
}

export function TextInput({ style, ...rest }: TextInputProps) {
  return <RNTextInput {...rest} style={[{ fontFamily: fontFor() }, style]} />;
}
