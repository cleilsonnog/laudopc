"use server";

import bcrypt from "bcryptjs";
import { eq, sql } from "drizzle-orm";
import { revalidatePath } from "next/cache";
import { db } from "@/db";
import { licenses, stores, users } from "@/db/schema";
import { requireAdmin } from "@/lib/auth";
import { isUniqueViolation } from "@/lib/forms";
import { newLicenseKey, newTempPassword } from "@/lib/keys";
import { fieldErrors, newStoreSchema, type FormState } from "@/lib/validations";

export type NewStoreState =
  | (FormState & { created?: { store: string; email: string; password: string; licenseKey: string } })
  | undefined;

// Cadastro manual de loja (até a venda automática da etapa 4): loja + conta do dono + primeira chave.
export async function createStore(_state: NewStoreState, formData: FormData): Promise<NewStoreState> {
  await requireAdmin();
  const parsed = newStoreSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { errors: fieldErrors(parsed.error) };
  const { ownerName, ownerEmail, ...store } = parsed.data;

  const password = newTempPassword();
  const license = newLicenseKey();
  const passwordHash = await bcrypt.hash(password, 10);
  try {
    await db.transaction(async (tx) => {
      const [created] = await tx.insert(stores).values(store).returning({ id: stores.id });
      await tx.insert(users).values({ storeId: created.id, name: ownerName, email: ownerEmail, passwordHash, role: "DONO" });
      await tx.insert(licenses).values({ storeId: created.id, keyHash: license.hash, keyHint: license.hint });
    });
  } catch (error) {
    if (isUniqueViolation(error, "users_email_uq")) return { errors: { ownerEmail: ["Este e-mail já tem conta."] } };
    throw error;
  }
  revalidatePath("/admin");
  return { ok: true, created: { store: store.name, email: ownerEmail, password, licenseKey: license.key } };
}

// Desativar a loja tira todos do painel, trava as chaves e o link público (ex.: estorno).
export async function setStoreActive(id: string, active: boolean) {
  await requireAdmin();
  if (typeof id !== "string") return;
  await db.transaction(async (tx) => {
    await tx.update(stores).set({ active: Boolean(active) }).where(eq(stores.id, id));
    await tx.update(users).set({ sessionVersion: sql`${users.sessionVersion} + 1` }).where(eq(users.storeId, id));
  });
  revalidatePath("/admin");
}
