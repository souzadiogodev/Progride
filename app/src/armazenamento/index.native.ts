import * as SecureStore from 'expo-secure-store';

// Celular: refresh token no SecureStore (Keychain/Keystore).
export const lerSeguro = (chave: string) => SecureStore.getItemAsync(chave);
export const gravarSeguro = (chave: string, valor: string) => SecureStore.setItemAsync(chave, valor);
export const apagarSeguro = (chave: string) => SecureStore.deleteItemAsync(chave);
