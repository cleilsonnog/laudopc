"use server";

import { and, count, eq } from "drizzle-orm";
import { revalidatePath } from "next/cache";
import { db } from "@/db";
import { services } from "@/db/schema";
import { requireStoreOwner } from "@/lib/auth";
import { MAX_SERVICES, SUGGESTION_CODES, SUGGESTIONS, serviceSchema } from "@/lib/servicos";
import { fieldErrors, type FormState } from "@/lib/validations";

const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

async function countServices(storeId: string) {
  const [{ n }] = await db.select({ n: count() }).from(services).where(eq(services.storeId, storeId));
  return n;
}

// Cria (sem id) ou altera (com id) um serviço da tabela.
export async function saveService(_state: FormState, formData: FormData): Promise<FormState> {
  const owner = await requireStoreOwner();
  const parsed = serviceSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { errors: fieldErrors(parsed.error) };
  const { title, price, code, benefit } = parsed.data;
  const values = { title, priceCents: price, code, benefit };

  const id = formData.get("id");
  if (typeof id === "string" && id) {
    if (!UUID.test(id)) return { message: "Serviço não encontrado." };
    await db.update(services).set(values).where(and(eq(services.id, id), eq(services.storeId, owner.store.id)));
    revalidatePath("/painel/servicos");
    return { ok: true, message: "Serviço salvo." };
  }

  if ((await countServices(owner.store.id)) >= MAX_SERVICES) {
    return { message: `Limite de ${MAX_SERVICES} serviços. Apague algum antes.` };
  }
  await db.insert(services).values({ ...values, storeId: owner.store.id });
  revalidatePath("/painel/servicos");
  return { ok: true, message: "Serviço adicionado." };
}

export async function deleteService(id: string) {
  const owner = await requireStoreOwner();
  if (typeof id !== "string" || !UUID.test(id)) return;
  await db.delete(services).where(and(eq(services.id, id), eq(services.storeId, owner.store.id)));
  revalidatePath("/painel/servicos");
}

// Primeira vez: cria a lista sugerida, sem preço, para a loja só preencher os valores.
export async function addSuggestedServices() {
  const owner = await requireStoreOwner();
  if ((await countServices(owner.store.id)) > 0) return;
  await db.insert(services).values(
    SUGGESTION_CODES.map((code) => ({
      storeId: owner.store.id,
      code,
      title: SUGGESTIONS[code].title,
      benefit: SUGGESTIONS[code].benefit,
      priceCents: 0,
    })),
  );
  revalidatePath("/painel/servicos");
}
