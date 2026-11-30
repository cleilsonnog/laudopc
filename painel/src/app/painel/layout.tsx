import { AppShell } from "@/components/app-shell";
import { requireStoreUser } from "@/lib/auth";

export default async function PainelLayout({ children }: LayoutProps<"/painel">) {
  const user = await requireStoreUser();
  const links = [{ href: "/painel", label: "Laudos" }];
  if (user.role === "DONO")
    links.push(
      { href: "/painel/servicos", label: "Serviços e preços" },
      { href: "/painel/loja", label: "Loja e licença" },
      { href: "/painel/equipe", label: "Equipe" },
    );
  links.push({ href: "/painel/senha", label: "Minha senha" });
  return (
    <AppShell links={links} subtitle={user.store.name} userName={user.name}>
      {children}
    </AppShell>
  );
}
