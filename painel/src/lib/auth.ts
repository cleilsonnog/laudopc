import "server-only";
import { eq } from "drizzle-orm";
import { redirect } from "next/navigation";
import { cache } from "react";
import { db } from "@/db";
import { users } from "@/db/schema";
import { readSession } from "./session";

export type CurrentUser = {
  id: string;
  name: string;
  email: string;
  role: "DONO" | "TECNICO";
  isAdmin: boolean;
  store: { id: string; name: string } | null;
};

// Camada de acesso: toda página e toda action passa por aqui.
export const getCurrentUser = cache(async (): Promise<CurrentUser | null> => {
  const session = await readSession();
  if (!session) return null;

  const user = await db.query.users.findFirst({
    where: eq(users.id, session.userId),
    columns: { id: true, name: true, email: true, role: true, isAdmin: true, active: true, sessionVersion: true },
    with: { store: { columns: { id: true, name: true, active: true } } },
  });
  if (!user || !user.active || user.sessionVersion !== session.v) return null;
  // Loja desativada (ex.: estorno): ninguém dela entra.
  if (user.store && !user.store.active) return null;

  return {
    id: user.id,
    name: user.name,
    email: user.email,
    role: user.role,
    isAdmin: user.isAdmin,
    store: user.store ? { id: user.store.id, name: user.store.name } : null,
  };
});

export async function requireUser(): Promise<CurrentUser> {
  const user = await getCurrentUser();
  if (!user) redirect("/login");
  return user;
}

// Usuário de uma loja (a equipe LaudoPC não tem loja e vai para /admin).
export async function requireStoreUser(): Promise<CurrentUser & { store: { id: string; name: string } }> {
  const user = await requireUser();
  if (!user.store) redirect(user.isAdmin ? "/admin" : "/login");
  return user as CurrentUser & { store: { id: string; name: string } };
}

// Dados da loja, chaves de licença e equipe: só o dono.
export async function requireStoreOwner() {
  const user = await requireStoreUser();
  if (user.role !== "DONO") redirect("/painel");
  return user;
}

export async function requireAdmin() {
  const user = await requireUser();
  if (!user.isAdmin) redirect("/painel");
  return user;
}
