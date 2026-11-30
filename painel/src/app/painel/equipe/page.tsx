import type { Metadata } from "next";
import { asc, eq } from "drizzle-orm";
import { Badge, Button, Card, PageHeader } from "@/components/ui";
import { db } from "@/db";
import { users } from "@/db/schema";
import { requireStoreOwner } from "@/lib/auth";
import { setTechnicianActive } from "./actions";
import { TechnicianForm } from "./technician-form";

export const metadata: Metadata = { title: "Equipe" };

export default async function EquipePage() {
  const owner = await requireStoreOwner();
  const team = await db
    .select({ id: users.id, name: users.name, email: users.email, role: users.role, active: users.active })
    .from(users)
    .where(eq(users.storeId, owner.store.id))
    .orderBy(asc(users.role), asc(users.name));

  return (
    <>
      <PageHeader title="Equipe" description="Técnicos veem e enviam laudos; só o dono mexe na loja, nas chaves e na equipe." />
      <div className="space-y-6">
        <Card>
          <TechnicianForm />
        </Card>
        <Card className="p-0 sm:p-0">
          <ul className="divide-y divide-slate-100">
            {team.map((u) => (
              <li key={u.id} className="flex flex-wrap items-center justify-between gap-2 px-4 py-3">
                <span>
                  <span className="block font-medium">{u.name}</span>
                  <span className="block text-sm text-slate-500">{u.email}</span>
                </span>
                <span className="flex items-center gap-2">
                  <Badge tone={u.role === "DONO" ? "blue" : "slate"}>{u.role === "DONO" ? "Dono" : "Técnico"}</Badge>
                  {!u.active && <Badge tone="red">Desativado</Badge>}
                  {u.role === "TECNICO" && (
                    <form action={setTechnicianActive.bind(null, u.id, !u.active)}>
                      <Button variant="ghost">{u.active ? "Desativar" : "Reativar"}</Button>
                    </form>
                  )}
                </span>
              </li>
            ))}
          </ul>
        </Card>
      </div>
    </>
  );
}
