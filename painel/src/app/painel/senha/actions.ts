"use server";

import bcrypt from "bcryptjs";
import { eq, sql } from "drizzle-orm";
import { db } from "@/db";
import { users } from "@/db/schema";
import { requireUser } from "@/lib/auth";
import { hit, isLimited, LIMITS, WAIT_MESSAGE } from "@/lib/rate-limit";
import { createSession } from "@/lib/session";
import { fieldErrors, passwordSchema, type FormState } from "@/lib/validations";

export async function changePassword(_state: FormState, formData: FormData): Promise<FormState> {
  const me = await requireUser();
  const parsed = passwordSchema.safeParse(Object.fromEntries(formData));
  if (!parsed.success) return { errors: fieldErrors(parsed.error) };

  const key = `password:${me.id}`;
  if (await isLimited(key, LIMITS.loginEmail)) return { message: WAIT_MESSAGE };

  const user = await db.query.users.findFirst({ where: eq(users.id, me.id), columns: { passwordHash: true } });
  if (!user || !(await bcrypt.compare(parsed.data.current, user.passwordHash))) {
    await hit(key);
    return { errors: { current: ["Senha atual incorreta"] } };
  }

  // Sobe a versão: os outros aparelhos saem; este ganha uma sessão nova.
  const [updated] = await db
    .update(users)
    .set({ passwordHash: await bcrypt.hash(parsed.data.next, 10), sessionVersion: sql`${users.sessionVersion} + 1` })
    .where(eq(users.id, me.id))
    .returning({ v: users.sessionVersion });
  await createSession(me.id, updated.v);
  return { ok: true, message: "Senha alterada. Os outros aparelhos foram desconectados." };
}
