import Link from "next/link";
import type { ReactNode } from "react";
import { logout } from "@/app/login/actions";
import { Logo } from "./ui";

export function AppShell({
  links,
  subtitle,
  userName,
  children,
}: {
  links: { href: string; label: string }[];
  subtitle: string;
  userName: string;
  children: ReactNode;
}) {
  return (
    <div className="flex flex-1 flex-col">
      <header className="no-print border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-6 gap-y-2 px-4 py-3">
          <Link href={links[0]?.href ?? "/"} className="flex items-center gap-3">
            <Logo className="text-lg" />
            <span className="hidden text-sm text-slate-500 sm:inline">{subtitle}</span>
          </Link>
          <nav className="flex flex-1 flex-wrap gap-1 text-sm">
            {links.map((l) => (
              <Link key={l.href} href={l.href} className="rounded-md px-3 py-2 text-slate-700 hover:bg-slate-100">
                {l.label}
              </Link>
            ))}
          </nav>
          <div className="flex items-center gap-2 text-sm text-slate-600">
            <span>{userName}</span>
            <form action={logout}>
              <button className="rounded-md px-3 py-2 hover:bg-slate-100">Sair</button>
            </form>
          </div>
        </div>
      </header>
      <main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6">{children}</main>
    </div>
  );
}
