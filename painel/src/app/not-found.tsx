import { ButtonLink } from "@/components/ui";

export default function NotFound() {
  return (
    <main className="mx-auto w-full max-w-md flex-1 px-4 py-16 text-center">
      <h1 className="text-xl font-semibold">Página não encontrada</h1>
      <p className="mt-2 text-slate-600">Confira o link. Se recebeu o laudo de uma loja, peça o link de novo.</p>
      <ButtonLink href="/" variant="secondary" className="mt-6">
        Ir para o início
      </ButtonLink>
    </main>
  );
}
