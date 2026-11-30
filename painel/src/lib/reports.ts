import "server-only";
import { and, eq, isNull, sql } from "drizzle-orm";
import { db } from "@/db";
import { budgetItems, licenses, reports, stores } from "@/db/schema";
import { isUniqueViolation } from "./forms";
import { hashLicenseKey, newPublicCode } from "./keys";
import type { Laudo } from "./laudo-schema";

// O link do QR code vale 30 dias (depois a loja ainda vê no painel).
export const PUBLIC_LINK_DAYS = 30;

export function publicUrl(code: string) {
  const base = (process.env.PUBLIC_URL ?? "http://localhost:3000").replace(/\/+$/, "");
  return `${base}/l/${code}`;
}

// Chave de licença ativa -> loja ativa. Nulo se a chave não existe, foi revogada ou a loja está desativada.
export async function storeForLicenseKey(key: string) {
  const [row] = await db
    .select({ licenseId: licenses.id, storeId: stores.id })
    .from(licenses)
    .innerJoin(stores, eq(stores.id, licenses.storeId))
    .where(and(eq(licenses.keyHash, hashLicenseKey(key)), isNull(licenses.revokedAt), eq(stores.active, true)));
  return row ?? null;
}

// Próximo número de OS da loja: o maior número já usado + 1, mantendo os zeros à esquerda ("001" → "002").
// Números com letras ("A-15") são ignorados. Sem nenhum número ainda: "1".
export function nextOsAfter(last: string | null | undefined) {
  if (!last || !/^\d{1,12}$/.test(last)) return "1";
  return String(BigInt(last) + BigInt(1)).padStart(last.length, "0");
}

export async function nextOsNumber(storeId: string, executor: Pick<typeof db, "execute"> = db) {
  const result = await executor.execute<{ os: string | null }>(sql`
    select os_number as os from ${reports}
    where ${reports.storeId} = ${storeId} and os_number ~ '^[0-9]{1,12}$'
    order by os_number::numeric desc, length(os_number) desc
    limit 1`);
  return nextOsAfter(result.rows[0]?.os);
}

export async function createReport(storeId: string, licenseId: string, laudo: Laudo) {
  const criticalCount = laudo.checks.filter((c) => c.status === "CRITICO").length;
  const attentionCount = laudo.checks.filter((c) => c.status === "ATENCAO").length;
  const expiresAt = new Date(Date.now() + PUBLIC_LINK_DAYS * 24 * 60 * 60 * 1000);

  // Colisão do código aleatório é quase impossível, mas se acontecer tenta outro.
  for (let attempt = 0; ; attempt++) {
    const publicCode = newPublicCode();
    try {
      const report = await db.transaction(async (tx) => {
        // Laudo sem número de OS: o painel numera na sequência da loja.
        if (!laudo.service.osNumber) {
          laudo = { ...laudo, service: { ...laudo.service, osNumber: await nextOsNumber(storeId, tx) } };
        }
        const [created] = await tx
          .insert(reports)
          .values({
            storeId,
            publicCode,
            osNumber: laudo.service.osNumber ?? null,
            customerName: laudo.service.customerName,
            customerPhone: laudo.service.customerPhone?.replace(/\D/g, "") || null,
            computerName: laudo.computer.name ?? null,
            criticalCount,
            attentionCount,
            data: laudo,
            generatedAt: new Date(laudo.generatedAt),
            expiresAt,
          })
          .returning({ id: reports.id, publicCode: reports.publicCode, expiresAt: reports.expiresAt, osNumber: reports.osNumber });

        if (laudo.budget.items.length) {
          await tx.insert(budgetItems).values(
            laudo.budget.items.map((item, position) => ({
              reportId: created.id,
              position,
              priority: item.priority,
              title: item.title,
              reason: item.reason ?? null,
              benefit: item.benefit ?? null,
              priceCents: item.priceCents,
              status: item.removedAtStore ? ("REMOVIDO_LOJA" as const) : ("PROPOSTO" as const),
            })),
          );
        }
        await tx.update(licenses).set({ lastUsedAt: sql`now()` }).where(eq(licenses.id, licenseId));
        return created;
      });
      return { ...report, url: publicUrl(report.publicCode) };
    } catch (error) {
      if (attempt < 2 && isUniqueViolation(error, "reports_public_code_uq")) continue;
      throw error;
    }
  }
}
