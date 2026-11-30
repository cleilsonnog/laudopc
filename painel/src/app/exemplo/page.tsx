import type { Metadata } from "next";
import Link from "next/link";
import { LaudoView } from "@/components/laudo-view";
import { Logo } from "@/components/ui";
import { ITENS_EXEMPLO, LAUDO_EXEMPLO, LOJA_EXEMPLO } from "@/lib/laudo-exemplo";

export const metadata: Metadata = {
  title: "Laudo de exemplo",
  description: "Veja como o seu cliente recebe o laudo do LaudoPC no celular.",
};

export default function ExemploPage() {
  return (
    <main className="flex-1">
      <div className="sticky top-0 z-10 border-b border-slate-200 bg-white/80 backdrop-blur">
        <div className="mx-auto flex max-w-2xl items-center justify-between gap-3 px-3 py-2.5">
          <Link href="/" aria-label="LaudoPC, página inicial">
            <Logo />
          </Link>
          <Link
            href="/#preco"
            className="inline-flex min-h-9 items-center rounded-full bg-brand-700 px-4 text-sm font-medium text-white hover:bg-brand-800"
          >
            Quero para minha loja
          </Link>
        </div>
      </div>
      <div className="mx-auto w-full max-w-2xl px-3 py-4 sm:py-8">
        <p className="mb-4 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-900">
          Exemplo com dados fictícios. É assim que o seu cliente vê o laudo ao abrir o link.
        </p>
        <LaudoView store={LOJA_EXEMPLO} laudo={LAUDO_EXEMPLO} items={ITENS_EXEMPLO} osNumber="1042" />
      </div>
    </main>
  );
}
