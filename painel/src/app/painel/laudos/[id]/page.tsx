import type { Metadata } from "next";
import { and, eq } from "drizzle-orm";
import { notFound } from "next/navigation";
import QRCode from "qrcode";
import { CopyButton } from "@/components/copy-button";
import { LaudoView } from "@/components/laudo-view";
import { ButtonLink, Card } from "@/components/ui";
import { db } from "@/db";
import { reports } from "@/db/schema";
import { requireStoreUser } from "@/lib/auth";
import { formatDate, formatDateTime, whatsappLink } from "@/lib/format";
import { publicUrl } from "@/lib/reports";

export const metadata: Metadata = { title: "Laudo" };

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export default async function LaudoPage({ params }: PageProps<"/painel/laudos/[id]">) {
  const user = await requireStoreUser();
  const { id } = await params;
  if (!UUID.test(id)) notFound();

  // Sempre filtrado pela loja: um id de outra loja dá 404.
  const report = await db.query.reports.findFirst({
    where: and(eq(reports.id, id), eq(reports.storeId, user.store.id)),
    with: {
      store: { columns: { name: true, city: true, whatsapp: true, footerNote: true } },
      budgetItems: { orderBy: (b, { asc }) => [asc(b.position)] },
    },
  });
  if (!report) notFound();

  const url = publicUrl(report.publicCode);
  const expired = report.expiresAt < new Date();
  const qr = await QRCode.toString(url, { type: "svg", margin: 1, errorCorrectionLevel: "M" });
  const message = `Olá, ${report.customerName.split(" ")[0]}! Segue o laudo do seu computador feito pela ${report.store.name}: ${url}`;

  return (
    <div className="grid gap-6 lg:grid-cols-[1fr_18rem]">
      <div className="order-2 lg:order-1">
        <LaudoView store={report.store} laudo={report.data} items={report.budgetItems} osNumber={report.osNumber} />
      </div>
      <aside className="no-print order-1 space-y-4 lg:order-2">
        <Card className="space-y-3">
          <h2 className="font-semibold">Link do cliente</h2>
          {expired ? (
            <p className="text-sm text-red-700">O link expirou em {formatDate(report.expiresAt)}.</p>
          ) : (
            <>
              <div className="mx-auto w-48" dangerouslySetInnerHTML={{ __html: qr }} />
              <p className="text-center text-xs text-slate-500">Válido até {formatDate(report.expiresAt)}</p>
              <div className="flex flex-wrap gap-2">
                <CopyButton text={url} label="Copiar link" />
                {report.customerPhone && (
                  <ButtonLink href={whatsappLink(report.customerPhone, message)} target="_blank" rel="noopener">
                    Enviar no WhatsApp
                  </ButtonLink>
                )}
              </div>
            </>
          )}
          <p className="text-sm text-slate-600">
            {report.firstViewedAt ? `Cliente abriu em ${formatDateTime(report.firstViewedAt)}.` : "O cliente ainda não abriu."}
          </p>
        </Card>
      </aside>
    </div>
  );
}
