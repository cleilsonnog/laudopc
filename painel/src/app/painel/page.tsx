import type { Metadata } from "next";
import { and, desc, eq, ilike, or } from "drizzle-orm";
import Link from "next/link";
import { HealthSummary } from "@/components/status";
import { Badge, Card, Input, PageHeader } from "@/components/ui";
import { db } from "@/db";
import { reports } from "@/db/schema";
import { requireStoreUser } from "@/lib/auth";
import { formatDateTime, formatPhone } from "@/lib/format";

export const metadata: Metadata = { title: "Laudos" };

const PAGE = 50;

export default async function LaudosPage({ searchParams }: PageProps<"/painel">) {
  const user = await requireStoreUser();
  const sp = await searchParams;
  const q = (typeof sp.q === "string" ? sp.q : "").trim().slice(0, 80);

  const like = `%${q.replace(/[\\%_]/g, (c) => `\\${c}`)}%`;
  const digits = q.replace(/\D/g, "");
  const rows = await db
    .select({
      id: reports.id,
      customerName: reports.customerName,
      customerPhone: reports.customerPhone,
      osNumber: reports.osNumber,
      computerName: reports.computerName,
      criticalCount: reports.criticalCount,
      attentionCount: reports.attentionCount,
      generatedAt: reports.generatedAt,
      firstViewedAt: reports.firstViewedAt,
    })
    .from(reports)
    .where(
      and(
        eq(reports.storeId, user.store.id),
        q
          ? or(
              ilike(reports.customerName, like),
              ilike(reports.osNumber, like),
              ilike(reports.computerName, like),
              digits.length >= 4 ? ilike(reports.customerPhone, `%${digits}%`) : undefined,
            )
          : undefined,
      ),
    )
    .orderBy(desc(reports.createdAt))
    .limit(PAGE);

  return (
    <>
      <PageHeader title="Laudos" description="Os laudos enviados pelo programa aparecem aqui." />
      <form className="mb-4 max-w-md" role="search">
        <Input name="q" defaultValue={q} placeholder="Buscar por cliente, OS, telefone ou computador" aria-label="Buscar" />
      </form>
      <Card className="p-0 sm:p-0">
        {rows.length === 0 ? (
          <p className="p-6 text-center text-slate-500">
            {q ? "Nenhum laudo encontrado." : "Nenhum laudo ainda. Rode o LaudoPC num computador para gerar o primeiro."}
          </p>
        ) : (
          <ul className="divide-y divide-slate-100">
            {rows.map((r) => (
              <li key={r.id}>
                <Link href={`/painel/laudos/${r.id}`} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-4 py-3 hover:bg-slate-50">
                  <span className="min-w-48 flex-1">
                    <span className="block font-medium text-slate-900">{r.customerName}</span>
                    <span className="block text-sm text-slate-500">
                      {[r.osNumber && `OS ${r.osNumber}`, r.computerName, formatPhone(r.customerPhone)].filter(Boolean).join(" · ")}
                    </span>
                  </span>
                  <HealthSummary critical={r.criticalCount} attention={r.attentionCount} />
                  {r.firstViewedAt ? <Badge tone="blue">Cliente abriu</Badge> : <Badge>Não aberto</Badge>}
                  <span className="w-32 text-right text-sm text-slate-500">{formatDateTime(r.generatedAt)}</span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      </Card>
      {rows.length === PAGE && <p className="mt-3 text-sm text-slate-500">Mostrando os {PAGE} mais recentes. Use a busca para achar os antigos.</p>}
    </>
  );
}
