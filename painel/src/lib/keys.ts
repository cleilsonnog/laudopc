import { createHash, randomBytes, randomInt } from "node:crypto";

// Sem 0/O, 1/I/L: a loja às vezes digita a chave lendo do papel.
const ALPHABET = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

function randomChars(n: number, alphabet = ALPHABET) {
  let out = "";
  for (let i = 0; i < n; i++) out += alphabet[randomInt(alphabet.length)];
  return out;
}

// Chave de licença: "LPC-XXXXX-XXXXX-XXXXX-XXXXX" (~99 bits). Mostrada uma vez; guardamos o hash.
export function newLicenseKey() {
  const groups = Array.from({ length: 4 }, () => randomChars(5));
  const key = `LPC-${groups.join("-")}`;
  return { key, hash: hashLicenseKey(key), hint: groups[3] };
}

export function normalizeLicenseKey(raw: string) {
  return raw.trim().toUpperCase().replace(/\s+/g, "");
}

export function hashLicenseKey(key: string) {
  return createHash("sha256").update(normalizeLicenseKey(key)).digest("hex");
}

// Código do link público do laudo (QR code): 14 caracteres base62 (~83 bits), curto para o QR.
const BASE62 = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
export function newPublicCode() {
  return randomChars(14, BASE62);
}

// Senha temporária para a conta nova da loja (mostrada uma vez ao admin).
export function newTempPassword() {
  return randomBytes(9).toString("base64url");
}
