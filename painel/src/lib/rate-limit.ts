import "server-only";
import { createHash } from "node:crypto";
import { and, count, eq, gt, lt } from "drizzle-orm";
import { headers } from "next/headers";
import { db } from "@/db";
import { loginAttempts } from "@/db/schema";

// Contador no Postgres (cada requisição pode cair numa instância diferente na Vercel).
// A chave é um hash: nada de e-mail ou IP em claro na tabela.
const hashKey = (key: string) => createHash("sha256").update(key).digest("base64url");

export type RateLimit = { limit: number; windowSeconds: number };

export const LIMITS = {
  loginEmail: { limit: 5, windowSeconds: 15 * 60 },
  loginIp: { limit: 30, windowSeconds: 15 * 60 },
  // Envio de laudos por chave de licença: folgado para loja movimentada, trava abuso de chave vazada.
  upload: { limit: 120, windowSeconds: 60 * 60 },
} satisfies Record<string, RateLimit>;

const since = (rule: RateLimit) => new Date(Date.now() - rule.windowSeconds * 1000);

export async function isLimited(key: string, rule: RateLimit): Promise<boolean> {
  const [row] = await db
    .select({ n: count() })
    .from(loginAttempts)
    .where(and(eq(loginAttempts.key, hashKey(key)), gt(loginAttempts.createdAt, since(rule))));
  return (row?.n ?? 0) >= rule.limit;
}

export async function hit(key: string) {
  await db.insert(loginAttempts).values({ key: hashKey(key) });
  // Limpeza de vez em quando, para a tabela não crescer.
  if (Math.random() < 0.02) {
    await db.delete(loginAttempts).where(lt(loginAttempts.createdAt, new Date(Date.now() - 24 * 60 * 60 * 1000)));
  }
}

export async function clearLimit(key: string) {
  await db.delete(loginAttempts).where(eq(loginAttempts.key, hashKey(key)));
}

// Na Vercel o x-forwarded-for é reescrito pela borda (não dá para forjar).
export async function clientIp(): Promise<string> {
  const h = await headers();
  return h.get("x-real-ip") ?? h.get("x-forwarded-for")?.split(",")[0]?.trim() ?? "local";
}

export const WAIT_MESSAGE = "Muitas tentativas. Espere alguns minutos e tente de novo.";
