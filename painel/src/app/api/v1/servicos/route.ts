import { asc, eq } from "drizzle-orm";
import { NextResponse, type NextRequest } from "next/server";
import { db } from "@/db";
import { services, stores } from "@/db/schema";
import { hit, isLimited, LIMITS } from "@/lib/rate-limit";
import { nextOsNumber, storeForLicenseKey } from "@/lib/reports";
import { SUGGESTION_CODES } from "@/lib/servicos";

// O programa baixa a tabela de preços e os dados da loja ao abrir (e guarda uma cópia para usar sem internet).
// Autenticação: "Authorization: Bearer <chave de licença>". Contrato em docs/api-laudo.md.
const error = (status: number, code: string, message: string) =>
  NextResponse.json({ error: code, message }, { status });

export async function GET(request: NextRequest) {
  const key = (request.headers.get("authorization") ?? "").match(/^Bearer\s+(\S{10,80})$/i)?.[1];
  if (!key) return error(401, "unauthorized", "Chave de licença ausente.");

  const limitKey = `servicos:${key.toUpperCase()}`;
  if (await isLimited(limitKey, LIMITS.upload)) {
    return error(429, "rate_limited", "Muitas consultas em pouco tempo. Tente de novo mais tarde.");
  }
  await hit(limitKey);

  const license = await storeForLicenseKey(key);
  if (!license) return error(401, "invalid_license", "Chave de licença inválida ou revogada.");

  const [store, rows, nextOs] = await Promise.all([
    db.query.stores.findFirst({
      where: eq(stores.id, license.storeId),
      columns: { name: true, city: true, whatsapp: true, footerNote: true },
    }),
    db
      .select({ code: services.code, title: services.title, benefit: services.benefit, priceCents: services.priceCents })
      .from(services)
      .where(eq(services.storeId, license.storeId))
      .orderBy(asc(services.title)),
    nextOsNumber(license.storeId),
  ]);

  const known = new Set<string>(SUGGESTION_CODES);
  return NextResponse.json(
    {
      store,
      // Sugestão para o campo "Nº da OS" do programa (o técnico pode trocar).
      nextOsNumber: nextOs,
      services: rows.map((s) => ({ ...s, code: s.code && known.has(s.code) ? s.code : null })),
    },
    { headers: { "Cache-Control": "no-store" } },
  );
}
