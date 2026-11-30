"use server";

import bcrypt from "bcryptjs";
import { and, eq, sql } from "drizzle-orm";
import { revalidatePath } from "next/cache";
import { db } from "@/db";
import { users } from "@/db/schema";
import { requireStoreOwner } from "@/lib/auth";
import { isUniqueViolation } from "@/lib/forms";
import { newTempPassword } from "@/lib/keys";
import { fieldErrors, technicianSchema, type FormState } from "@/lib/validations";

export type NewUserState = (FormState & { password?: string; email?: string }) | undefined;

export async function addTechnician(_state: NewUserState, formData: FormData): Promise<NewUserState> {
  const owner = await requireStoreOwner();
  const parsed = technicianSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { errors: fieldErrors(parsed.error) };

  const password = newTempPassword();
  try {
    await db.insert(users).values({
      storeId: owner.store.id,
      name: parsed.data.name,
      email: parsed.data.email,
      passwordHash: await bcrypt.hash(password, 10),
      role: "TECNICO",
    });
  } catch (error) {
    if (isUniqueViolation(error, "users_email_uq")) return { errors: { email: ["Este e-mail já tem conta."] } };
    throw error;
  }
  revalidatePath("/painel/equipe");
  return { ok: true, password, email: parsed.data.email };
}

// Desativar também derruba as sessões abertas (sobe a versão).
export async function setTechnicianActive(id: string, active: boolean) {
  const owner = await requireStoreOwner();
  if (typeof id !== "string" || id === owner.id) return;
  await db
    .update(users)
    .set({ active: Boolean(active), sessionVersion: sql`${users.sessionVersion} + 1` })
    .where(and(eq(users.id, id), eq(users.storeId, owner.store.id), eq(users.role, "TECNICO")));
  revalidatePath("/painel/equipe");
}
