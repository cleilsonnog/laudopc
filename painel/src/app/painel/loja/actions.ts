"use server";

import { and, count, eq, isNull } from "drizzle-orm";
import { revalidatePath } from "next/cache";
import { db } from "@/db";
import { licenses, stores } from "@/db/schema";
import { requireStoreOwner } from "@/lib/auth";
import { newLicenseKey } from "@/lib/keys";
import { fieldErrors, storeSchema, type FormState } from "@/lib/validations";

// Uma loja não precisa de muitas chaves (uma por pendrive/técnico).
const MAX_ACTIVE_KEYS = 10;

export async function saveStore(_state: FormState, formData: FormData): Promise<FormState> {
  const user = await requireStoreOwner();
  const parsed = storeSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { errors: fieldErrors(parsed.error) };
  await db.update(stores).set(parsed.data).where(eq(stores.id, user.store.id));
  revalidatePath("/painel", "layout");
  return { ok: true, message: "Dados salvos. Os laudos já mostram as mudanças." };
}

export type KeyState = { key?: string; message?: string } | undefined;

export async function createLicense(): Promise<KeyState> {
  const user = await requireStoreOwner();
  const [{ n }] = await db
    .select({ n: count() })
    .from(licenses)
    .where(and(eq(licenses.storeId, user.store.id), isNull(licenses.revokedAt)));
  if (n >= MAX_ACTIVE_KEYS) return { message: `Limite de ${MAX_ACTIVE_KEYS} chaves ativas. Revogue uma antes.` };

  const { key, hash, hint } = newLicenseKey();
  await db.insert(licenses).values({ storeId: user.store.id, keyHash: hash, keyHint: hint });
  revalidatePath("/painel/loja");
  return { key };
}

export async function revokeLicense(id: string) {
  const user = await requireStoreOwner();
  if (typeof id !== "string") return;
  await db
    .update(licenses)
    .set({ revokedAt: new Date() })
    .where(and(eq(licenses.id, id), eq(licenses.storeId, user.store.id), isNull(licenses.revokedAt)));
  revalidatePath("/painel/loja");
}
