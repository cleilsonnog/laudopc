import type { Metadata } from "next";
import { asc, eq } from "drizzle-orm";
import { Badge, Button, Card, PageHeader } from "@/components/ui";
import { db } from "@/db";
import { services } from "@/db/schema";
import { requireStoreOwner } from "@/lib/auth";
import { formatMoney } from "@/lib/format";
import { SUGGESTIONS, type SuggestionCode } from "@/lib/servicos";
import { addSuggestedServices, deleteService } from "./actions";
import { DeleteServiceButton } from "./delete-button";
import { ServiceForm } from "./service-form";

export const metadata: Metadata = { title: "Serviços e preços" };

const priceInput = (cents: number) =>
  (cents / 100).toLocaleString("pt-BR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export default async function ServicosPage() {
  const owner = await requireStoreOwner();
  const rows = await db
    .select()
    .from(services)
    .where(eq(services.storeId, owner.store.id))
    .orderBy(asc(services.title));
  const semPreco = rows.filter((r) => r.priceCents === 0).length;

  return (
    <>
      <PageHeader
        title="Serviços e preços"
        description="A tabela de preços da loja. O programa usa esta lista para montar o orçamento no fim do diagnóstico."
      />
      <div className="grid gap-6 lg:grid-cols-[1fr_24rem] lg:items-start">
        <Card className="p-0 sm:p-0">
          {rows.length === 0 ? (
            <div className="space-y-4 p-6">
              <p className="text-slate-700">Nenhum serviço cadastrado ainda.</p>
              <p className="text-sm text-slate-600">
                Comece pela lista sugerida: são os serviços que o diagnóstico costuma indicar. Depois é só colocar o
                preço de cada um.
              </p>
              <form action={addSuggestedServices}>
                <Button type="submit">Usar a lista sugerida</Button>
              </form>
            </div>
          ) : (
            <>
              {semPreco > 0 && (
                <p className="border-b border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
                  {semPreco === 1 ? "1 serviço está" : `${semPreco} serviços estão`} sem preço. Clique em Editar para
                  colocar o valor.
                </p>
              )}
              <ul className="divide-y divide-slate-100">
                {rows.map((s) => (
                  <li key={s.id} className="px-4 py-3">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="font-medium">{s.title}</p>
                        {s.code && SUGGESTIONS[s.code as SuggestionCode] && (
                          <p className="text-sm text-slate-500">
                            Sugerido automaticamente: {SUGGESTIONS[s.code as SuggestionCode].when}
                          </p>
                        )}
                      </div>
                      {s.priceCents > 0 ? (
                        <p className="font-semibold whitespace-nowrap">{formatMoney(s.priceCents)}</p>
                      ) : (
                        <Badge tone="amber">Sem preço</Badge>
                      )}
                    </div>
                    <details className="mt-2 group">
                      <summary className="cursor-pointer text-sm text-brand-700 hover:underline">Editar</summary>
                      <div className="mt-3 space-y-3 rounded-lg bg-slate-50 p-4">
                        <ServiceForm
                          service={{
                            id: s.id,
                            code: s.code,
                            title: s.title,
                            benefit: s.benefit,
                            price: priceInput(s.priceCents),
                          }}
                        />
                        <DeleteServiceButton action={deleteService.bind(null, s.id)} />
                      </div>
                    </details>
                  </li>
                ))}
              </ul>
            </>
          )}
        </Card>
        <Card>
          <h2 className="mb-4 text-lg font-semibold">Novo serviço</h2>
          <ServiceForm />
        </Card>
      </div>
    </>
  );
}
