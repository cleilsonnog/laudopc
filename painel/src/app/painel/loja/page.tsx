import type { Metadata } from "next";
import { and, asc, eq, isNull } from "drizzle-orm";
import { Card, PageHeader } from "@/components/ui";
import { db } from "@/db";
import { licenses, stores } from "@/db/schema";
import { requireStoreOwner } from "@/lib/auth";
import { formatDateTime } from "@/lib/format";
import { LicensePanel } from "./license-panel";
import { StoreForm } from "./store-form";

export const metadata: Metadata = { title: "Loja e licença" };

export default async function LojaPage() {
  const user = await requireStoreOwner();
  const [store, keys] = await Promise.all([
    db.query.stores.findFirst({
      where: eq(stores.id, user.store.id),
      columns: { name: true, city: true, whatsapp: true, footerNote: true },
    }),
    db
      .select({ id: licenses.id, keyHint: licenses.keyHint, createdAt: licenses.createdAt, lastUsedAt: licenses.lastUsedAt })
      .from(licenses)
      .where(and(eq(licenses.storeId, user.store.id), isNull(licenses.revokedAt)))
      .orderBy(asc(licenses.createdAt)),
  ]);

  return (
    <>
      <PageHeader title="Loja e licença" />
      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <h2 className="mb-1 text-lg font-semibold">Dados que aparecem no laudo</h2>
          <p className="mb-4 text-sm text-slate-600">O cliente vê estes dados no celular, junto com o laudo.</p>
          <StoreForm store={store!} />
        </Card>
        <Card>
          <h2 className="mb-1 text-lg font-semibold">Chaves de licença</h2>
          <p className="mb-4 text-sm text-slate-600">
            O programa usa a chave para enviar os laudos para este painel. Se um pendrive for perdido, revogue a chave dele.
          </p>
          <LicensePanel
            licenses={keys.map((k) => ({
              id: k.id,
              keyHint: k.keyHint,
              createdAt: formatDateTime(k.createdAt),
              lastUsedAt: k.lastUsedAt ? formatDateTime(k.lastUsedAt) : null,
            }))}
          />
        </Card>
      </div>
    </>
  );
}
