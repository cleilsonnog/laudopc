"use server";

import bcrypt from "bcryptjs";
import { eq } from "drizzle-orm";
import { redirect } from "next/navigation";
import { db } from "@/db";
import { users } from "@/db/schema";
import { clearLimit, clientIp, hit, isLimited, LIMITS, WAIT_MESSAGE } from "@/lib/rate-limit";
import { createSession, deleteSession } from "@/lib/session";
import { fieldErrors, loginSchema, type FormState } from "@/lib/validations";

// Com e-mail inexistente o bcrypt roda igual: o tempo de resposta não denuncia quem tem conta.
const DUMMY_HASH = "$2b$10$L9mMA0CnlMDovMpmbTC7GeCtUSz8DUrSukgpA92WVVIEfrIkqhrrO";

export async function login(_state: FormState, formData: FormData): Promise<FormState> {
  const parsed = loginSchema.safeParse({ email: formData.get("email"), password: formData.get("password") });
  if (!parsed.success) return { errors: fieldErrors(parsed.error) };

  const emailKey = `login:email:${parsed.data.email}`;
  const ipKey = `login:ip:${await clientIp()}`;
  if ((await isLimited(emailKey, LIMITS.loginEmail)) || (await isLimited(ipKey, LIMITS.loginIp))) {
    return { message: WAIT_MESSAGE };
  }

  const user = await db.query.users.findFirst({
    where: eq(users.email, parsed.data.email),
    columns: { id: true, passwordHash: true, active: true, sessionVersion: true, isAdmin: true, storeId: true },
  });
  const valid = await bcrypt.compare(parsed.data.password, user?.passwordHash ?? DUMMY_HASH);
  if (!user || !valid || !user.active) {
    await Promise.all([hit(emailKey), hit(ipKey)]);
    return { message: "E-mail ou senha incorretos." };
  }

  await clearLimit(emailKey);
  await createSession(user.id, user.sessionVersion);
  redirect(user.storeId ? "/painel" : "/admin");
}

export async function logout() {
  await deleteSession();
  redirect("/login");
}
