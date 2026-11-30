import type { Metadata } from "next";
import { and, eq, isNull } from "drizzle-orm";
import { notFound } from "next/navigation";
import { LaudoView } from "@/components/laudo-view";
import { db } from "@/db";
import { reports } from "@/db/schema";
import { formatDate } from "@/lib/format";

// Laudo é dado do cliente: fora de buscadores.
export const metadata: Metadata = { title: "Laudo técnico", robots: { index: false, follow: false } };

export default async function PublicLaudoPage({ params }: PageProps<"/l/[code]">) {
  const { code } = await params;
  if (!/^[0-9A-Za-z]{14}$/.test(code)) notFound();

  const report = await db.query.reports.findFirst({
    where: eq(reports.publicCode, code),
    with: {
      store: { columns: { name: true, city: true, whatsapp: true, footerNote: true, active: true } },
      budgetItems: { orderBy: (b, { asc }) => [asc(b.position)] },
    },
  });
  if (!report || !report.store.active) notFound();

  if (report.expiresAt < new Date()) {
    return (
      <main className="mx-auto w-full max-w-md flex-1 px-4 py-16 text-center">
        <h1 className="text-xl font-semibold">Este link expirou</h1>
        <p className="mt-2 text-slate-600">
          O laudo ficou disponível até {formatDate(report.expiresAt)}. Peça uma cópia para {report.store.name}.
        </p>
      </main>
    );
  }

  // Primeira abertura pelo cliente (a loja vê no painel que ele abriu).
  if (!report.firstViewedAt) {
    await db
      .update(reports)
      .set({ firstViewedAt: new Date() })
      .where(and(eq(reports.id, report.id), isNull(reports.firstViewedAt)));
  }

  return (
    <main className="mx-auto w-full max-w-2xl flex-1 px-3 py-4 sm:py-8">
      <LaudoView store={report.store} laudo={report.data} items={report.budgetItems} osNumber={report.osNumber} />
      <p className="mt-4 text-center text-xs text-slate-400">Link válido até {formatDate(report.expiresAt)}</p>
    </main>
  );
}
