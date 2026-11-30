import { AppShell } from "@/components/app-shell";
import { requireAdmin } from "@/lib/auth";

export default async function AdminLayout({ children }: LayoutProps<"/admin">) {
  const user = await requireAdmin();
  return (
    <AppShell
      links={[
        { href: "/admin", label: "Lojas" },
        { href: "/admin/senha", label: "Minha senha" },
      ]}
      subtitle="Administração"
      userName={user.name}
    >
      {children}
    </AppShell>
  );
}
