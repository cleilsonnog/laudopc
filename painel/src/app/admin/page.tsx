import type { Metadata } from "next";
import { count, desc, eq } from "drizzle-orm";
import { Badge, Button, Card, PageHeader } from "@/components/ui";
import { db } from "@/db";
import { reports, stores } from "@/db/schema";
import { requireAdmin } from "@/lib/auth";
import { formatDate } from "@/lib/format";
import { setStoreActive } from "./actions";
import { NewStoreForm } from "./store-form";

export const metadata: Metadata = { title: "Lojas" };

export default async function AdminPage() {
  await requireAdmin();
  const rows = await db
    .select({ id: stores.id, name: stores.name, city: stores.city, active: stores.active, createdAt: stores.createdAt, laudos: count(reports.id) })
    .from(stores)
    .leftJoin(reports, eq(reports.storeId, stores.id))
    .groupBy(stores.id)
    .orderBy(desc(stores.createdAt));

  return (
    <>
      <PageHeader title="Lojas" description="Cadastro manual de lojas até a venda automática (etapa 4)." />
      <div className="space-y-6">
        <Card>
          <h2 className="mb-4 text-lg font-semibold">Nova loja</h2>
          <NewStoreForm />
        </Card>
        <Card className="p-0 sm:p-0">
          {rows.length === 0 ? (
            <p className="p-6 text-center text-slate-500">Nenhuma loja ainda.</p>
          ) : (
            <ul className="divide-y divide-slate-100">
              {rows.map((s) => (
                <li key={s.id} className="flex flex-wrap items-center justify-between gap-2 px-4 py-3">
                  <span>
                    <span className="block font-medium">{s.name}</span>
                    <span className="block text-sm text-slate-500">
                      {[s.city, `desde ${formatDate(s.createdAt)}`, `${s.laudos} laudos`].filter(Boolean).join(" · ")}
                    </span>
                  </span>
                  <span className="flex items-center gap-2">
                    {!s.active && <Badge tone="red">Desativada</Badge>}
                    <form action={setStoreActive.bind(null, s.id, !s.active)}>
                      <Button variant="ghost">{s.active ? "Desativar" : "Reativar"}</Button>
                    </form>
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>
    </>
  );
}
