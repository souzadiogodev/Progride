import { Platform } from 'react-native';

/** Nome curto para a pessoa reconhecer o aparelho na lista de acessos (T13). */
function descrever(): string {
  if (Platform.OS !== 'web') return `App ${Platform.OS === 'ios' ? 'iPhone' : 'Android'} ${Platform.Version}`;
  const ua = navigator.userAgent;
  const sistema = /iPhone|iPad/.test(ua) ? 'iPhone' : /Android/.test(ua) ? 'Android' : /Windows/.test(ua) ? 'Windows' : /Mac/.test(ua) ? 'Mac' : 'Web';
  // A ordem importa: Edge e Opera também se dizem Chrome, e o Chrome também se diz Safari.
  const navegador = /Edg/.test(ua) ? 'Edge' : /OPR/.test(ua) ? 'Opera' : /Firefox|FxiOS/.test(ua) ? 'Firefox' : /Chrome|CriOS/.test(ua) ? 'Chrome' : /Safari/.test(ua) ? 'Safari' : 'navegador';
  return `${sistema} · ${navegador}`;
}

export const dispositivo = descrever();
