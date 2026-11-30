import type { Metadata } from "next";
import Link from "next/link";
import type { ReactNode } from "react";
import {
  BatteryVisual,
  BudgetVisual,
  CalendarVisual,
  DiskMapVisual,
  DiskVisual,
  HeroMockup,
  LoadVisual,
  PanelVisual,
} from "@/components/landing/visuals";
import { Logo } from "@/components/ui";
import { formatMoney, whatsappLink } from "@/lib/format";
import { OFERTA } from "@/lib/oferta";

export const metadata: Metadata = {
  title: {
    absolute: "LaudoPC · Laudo técnico de computador com a marca da sua loja",
  },
  description:
    "Rode do pendrive, analise disco, temperatura, bateria, memória e travamentos em minutos e entregue ao cliente um laudo com orçamento que ele abre no celular.",
  openGraph: {
    title: "LaudoPC · O laudo que faz o cliente aprovar o conserto",
    description:
      "Laudo técnico e orçamento de computador com a marca da sua loja, direto no celular do cliente.",
    locale: "pt_BR",
    type: "website",
  },
};

export default function Home() {
  const buyHref = OFERTA.salesWhatsapp
    ? whatsappLink(
        OFERTA.salesWhatsapp,
        "Olá! Quero comprar o LaudoPC para a minha loja.",
      )
    : null;

  return (
    <main className="flex-1 overflow-x-clip bg-white">
      <header className="sticky top-0 z-20 border-b border-white/5 bg-slate-950/70 text-white backdrop-blur-lg">
        <nav className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-3">
          <Link
            href="/"
            aria-label="LaudoPC, página inicial"
            className="text-lg"
          >
            <Logo dark />
          </Link>
          <div className="hidden items-center gap-7 text-sm text-slate-300 md:flex">
            <a href="#como-funciona" className="hover:text-white">
              Como funciona
            </a>
            <a href="#recursos" className="hover:text-white">
              Recursos
            </a>
            <a href="#preco" className="hover:text-white">
              Preço
            </a>
            <a href="#duvidas" className="hover:text-white">
              Dúvidas
            </a>
          </div>
          <div className="flex items-center gap-2">
            <Link
              href="/login"
              className="rounded-full px-3 py-2 text-sm text-slate-300 hover:text-white"
            >
              Entrar
            </Link>
            <a
              href="#preco"
              className="rounded-full bg-white px-4 py-2 text-sm font-medium text-slate-950 transition hover:bg-brand-100"
            >
              Quero o LaudoPC
            </a>
          </div>
        </nav>
      </header>

      {/* ---------- Topo ---------- */}
      <section className="relative isolate bg-slate-950 text-white">
        <div
          className="absolute inset-0 -z-10 overflow-hidden"
          aria-hidden="true"
        >
          <div className="absolute -top-40 left-1/2 h-[36rem] w-[60rem] -translate-x-1/2 rounded-full bg-brand-700/40 blur-3xl" />
          <div className="absolute top-1/3 -right-40 h-96 w-96 rounded-full bg-cyan-500/20 blur-3xl" />
          <div className="absolute inset-0 bg-[linear-gradient(to_right,rgb(255_255_255/0.04)_1px,transparent_1px),linear-gradient(to_bottom,rgb(255_255_255/0.04)_1px,transparent_1px)] bg-[size:48px_48px] [mask-image:radial-gradient(ellipse_at_top,black_30%,transparent_75%)]" />
        </div>

        <div className="mx-auto grid max-w-6xl items-center gap-16 px-4 pt-16 pb-28 lg:grid-cols-[1.05fr_1fr] lg:pt-24 lg:pb-36">
          <div>
            <p className="inline-flex items-center gap-2 rounded-full border border-white/10 bg-white/5 px-3 py-1 text-sm text-brand-200">
              <span className="size-1.5 rounded-full bg-emerald-400" />
              Para assistências técnicas e lojas de informática
            </p>
            <h1 className="mt-6 text-4xl font-semibold tracking-tight text-balance sm:text-6xl">
              O laudo que faz o cliente{" "}
              <span className="bg-gradient-to-r from-brand-300 to-cyan-300 bg-clip-text text-transparent">
                aprovar o conserto
              </span>
              .
            </h1>
            <p className="mt-6 max-w-xl text-lg text-pretty text-slate-300">
              Rode o LaudoPC do pendrive no computador do cliente. Em poucos
              minutos ele examina disco, temperatura, bateria, memória, rede e o
              histórico de travamentos do Windows, e monta um laudo com a marca da sua loja,
              pronto para abrir no celular.
            </p>
            <div className="mt-9 flex flex-wrap gap-3">
              <a
                href="#preco"
                className="inline-flex min-h-12 items-center rounded-full bg-brand-500 px-6 font-medium text-white shadow-lg shadow-brand-500/30 transition hover:bg-brand-400"
              >
                Quero para minha loja
              </a>
              <Link
                href="/exemplo"
                className="inline-flex min-h-12 items-center gap-2 rounded-full border border-white/15 px-6 font-medium text-white transition hover:bg-white/10"
              >
                Ver um laudo de exemplo <Arrow />
              </Link>
            </div>
            <ul className="mt-10 flex flex-wrap gap-x-6 gap-y-2 text-sm text-slate-400">
              <li className="inline-flex items-center gap-2">
                <Check className="text-emerald-400" /> Windows 7 ao 11
              </li>
              <li className="inline-flex items-center gap-2">
                <Check className="text-emerald-400" /> Só lê, não altera nada
              </li>
              <li className="inline-flex items-center gap-2">
                <Check className="text-emerald-400" /> Funciona sem internet
              </li>
            </ul>
          </div>
          <HeroMockup />
        </div>
      </section>

      {/* ---------- Problema → solução ---------- */}
      <section className="mx-auto max-w-6xl px-4 py-24 sm:py-32">
        <SectionHead
          eyebrow="Por que um laudo"
          title="Orçamento sem prova vira “vou pensar”"
          text="Quando o cliente não enxerga o defeito, o conserto parece empurrado. Com o laudo, quem fala é o próprio computador."
        />
        <div className="mt-14 grid gap-4 md:grid-cols-3">
          {(
            [
              [
                "O cliente não vê o defeito",
                "Ele lê o problema em linguagem simples, com os números do próprio computador e o que fazer a seguir.",
              ],
              [
                "Quem paga não estava no balcão",
                "O link vai pelo WhatsApp para quem decide. Marido, mãe, sócio: todo mundo vê o mesmo laudo.",
              ],
              [
                "Recusou e depois reclamou",
                "O serviço urgente recusado fica registrado no laudo, com data. Sua loja fica protegida.",
              ],
            ] as [string, string, boolean?][]
          ).map(([title, text, soon], i) => (
            <div
              key={title}
              className="reveal rounded-2xl border border-slate-200 bg-slate-50/60 p-6"
            >
              <span className="font-mono text-sm text-brand-600">0{i + 1}</span>
              <h3 className="mt-3 text-lg font-semibold text-slate-900">
                {title}
                {soon && <Soon />}
              </h3>
              <p className="mt-2 text-slate-600">{text}</p>
            </div>
          ))}
        </div>
      </section>

      {/* ---------- Como funciona ---------- */}
      <section
        id="como-funciona"
        className="scroll-mt-20 border-y border-slate-200 bg-slate-50 py-24 sm:py-32"
      >
        <div className="mx-auto max-w-6xl px-4">
          <SectionHead
            eyebrow="Como funciona"
            title="Três passos, sem instalar nada"
          />
          <ol className="relative mt-16 grid gap-10 md:grid-cols-3 md:gap-6">
            <div
              className="absolute top-6 right-[16%] left-[16%] hidden h-px bg-gradient-to-r from-brand-200 via-brand-400 to-brand-200 md:block"
              aria-hidden="true"
            />
            {[
              [
                "Plugue o pendrive",
                "Abra o LaudoPC no computador do cliente. Ele já vem com o nome, o logo e o WhatsApp da sua loja.",
              ],
              [
                "Deixe analisar",
                "Enquanto você anota o atendimento, ele verifica disco, temperatura, memória, bateria, rede e travamentos. Leva cerca de dois minutos.",
              ],
              [
                "Entregue o laudo",
                "Imprima, mostre o QR code no balcão ou mande o link pelo WhatsApp. O cliente abre no celular, sem baixar aplicativo.",
              ],
            ].map(([title, text, soon], i) => (
              <li key={title} className="reveal relative text-center">
                <span className="relative mx-auto flex size-12 items-center justify-center rounded-full bg-white text-lg font-semibold text-brand-700 shadow-sm ring-1 ring-brand-200">
                  {i + 1}
                </span>
                <h3 className="mt-5 text-lg font-semibold text-slate-900">
                  {title}
                </h3>
                <p className="mx-auto mt-2 max-w-xs text-slate-600">{text}</p>
                {soon && (
                  <p className="mt-2 text-sm text-slate-500">
                    {soon}
                    <Soon />
                  </p>
                )}
              </li>
            ))}
          </ol>
        </div>
      </section>

      {/* ---------- Recursos ---------- */}
      <section
        id="recursos"
        className="mx-auto max-w-6xl scroll-mt-20 px-4 py-24 sm:py-32"
      >
        <SectionHead
          eyebrow="O que entra no laudo"
          title="Cada problema com prova e recomendação"
          text="O LaudoPC lê o que o Windows e o hardware registram e traduz para o cliente entender."
        />
        <div className="mt-14 grid gap-4 md:grid-cols-6">
          <Feature
            className="md:col-span-3"
            title="Saúde do disco"
            text="SMART, setores danificados, desgaste do SSD, temperatura e horas ligado. HD, SSD SATA e NVMe."
          >
            <DiskVisual />
          </Feature>
          <Feature
            className="md:col-span-3"
            title="Travamentos dos últimos 30 dias"
            text="Telas azuis com o nome do erro, desligamentos sem aviso, falhas de leitura do disco e erros de hardware."
          >
            <CalendarVisual />
          </Feature>
          <Feature
            className="md:col-span-3"
            title="Teste de carga e temperatura"
            text="Um minuto com o processador no máximo. Se ele esquenta ou fica lento sob esforço, o laudo mostra e o orçamento já sugere a limpeza."
          >
            <LoadVisual />
          </Feature>
          <Feature
            className="md:col-span-3"
            title="Mapa do disco"
            text="Leitura de trechos espalhados do começo ao fim do disco, com um mapa colorido dos trechos lentos ou com erro. Testa também HD externo ou de outro computador ligado por USB."
          >
            <DiskMapVisual />
          </Feature>
          <Feature
            className="md:col-span-2"
            title="Bateria"
            text="Quanto da carga original ainda resta e quantos ciclos já fez."
          >
            <BatteryVisual />
          </Feature>
          <Feature
            className="md:col-span-4"
            title="Orçamento por prioridade"
            text="Urgente, recomendado, planejar ou opcional. O que o cliente recusar sai do total e fica registrado."
          >
            <BudgetVisual />
          </Feature>
          <Feature
            className="md:col-span-2"
            title="Ficha completa"
            text="Modelo, número de série, processador, memória, vídeo, discos e há quanto tempo o Windows foi instalado."
          />
          <Feature
            className="md:col-span-2"
            title="Memória e espaço"
            text="Se a memória é pouca para o Windows, se há encaixe livre e se o disco está ficando cheio."
          />
          <Feature
            className="md:col-span-2"
            title="A marca é sua"
            text="Laudo com o nome, o logo, a cidade e o WhatsApp da sua loja. O cliente fala com você em um toque."
          />
          <Feature
            className="md:col-span-2"
            title="Placa de vídeo"
            text="Integrada ou dedicada, driver com erro e travamentos no mês. Teste 3D de um minuto: trava, falha na imagem ou esquenta? Fica no laudo."
          />
          <Feature
            className="md:col-span-2"
            title="Rede e internet"
            text="Placa Wi-Fi e de cabo, sinal, driver com problema e se a internet responde."
          />
          <Feature
            className="md:col-span-2"
            title="Teclado tecla por tecla"
            text="O técnico aperta cada tecla e vê na tela quais funcionam. As que falharem vão para o laudo e para o orçamento."
          />
        </div>
      </section>

      {/* ---------- Painel na nuvem ---------- */}
      <section className="relative isolate overflow-hidden bg-slate-950 py-24 text-white sm:py-32">
        <div
          className="absolute -bottom-40 -left-20 -z-10 h-96 w-[40rem] rounded-full bg-brand-700/30 blur-3xl"
          aria-hidden="true"
        />
        <div className="mx-auto grid max-w-6xl items-center gap-14 px-4 lg:grid-cols-2">
          <div className="reveal">
            <p className="text-sm font-medium text-brand-300">Painel da loja</p>
            <h2 className="mt-3 text-3xl font-semibold tracking-tight text-balance sm:text-4xl">
              Todos os laudos num só lugar, e você sabe quando o cliente abriu
            </h2>
            <p className="mt-5 text-lg text-slate-300">
              Busque por cliente ou número da OS, reenvie o link e acompanhe
              quem já viu o orçamento. Cada técnico tem o seu acesso.
            </p>
            <ul className="mt-8 space-y-3 text-slate-200">
              {[
                ["Histórico de laudos por cliente e OS", false],
                ["Aviso de quando o cliente abriu o laudo", false],
                ["Cliente aprova ou recusa o orçamento pelo celular", true],
                ["Lembrete de manutenção pelo WhatsApp", true],
              ].map(([t, soon]) => (
                <li key={t as string} className="flex items-center gap-3">
                  <Check className="shrink-0 text-brand-300" />
                  <span>{t}</span>
                  {soon && (
                    <span className="rounded-full bg-white/10 px-2 py-0.5 text-xs text-brand-200">
                      em breve
                    </span>
                  )}
                </li>
              ))}
            </ul>
          </div>
          <div className="reveal">
            <PanelVisual />
          </div>
        </div>
      </section>

      {/* ---------- Confiança ---------- */}
      <section className="mx-auto max-w-6xl px-4 py-24 sm:py-32">
        <SectionHead
          eyebrow="Feito para a bancada"
          title="Seguro no computador do cliente"
        />
        <div className="mt-14 grid gap-px overflow-hidden rounded-2xl border border-slate-200 bg-slate-200 sm:grid-cols-2 lg:grid-cols-4">
          {[
            [
              "Só leitura",
              "Não apaga, não instala e não muda nenhuma configuração do computador.",
            ],
            [
              "O laudo sempre sai",
              "Cada etapa tem tempo limite. Se o Windows travar numa delas, ela é pulada e anotada.",
            ],
            [
              "Sem internet",
              "A análise e o laudo funcionam offline. A internet só serve para mandar o link.",
            ],
            [
              "Leve",
              "Um arquivo pequeno que roda do pendrive, do Windows 7 ao 11.",
            ],
          ].map(([t, d]) => (
            <div key={t} className="reveal bg-white p-6">
              <h3 className="font-semibold text-slate-900">{t}</h3>
              <p className="mt-2 text-sm text-slate-600">{d}</p>
            </div>
          ))}
        </div>
      </section>

      {/* ---------- Preço ---------- */}
      <section
        id="preco"
        className="scroll-mt-20 border-t border-slate-200 bg-slate-50 py-24 sm:py-32"
      >
        <div className="mx-auto max-w-6xl px-4">
          <SectionHead
            eyebrow="Preço"
            title="Pague uma vez, use em todo atendimento"
            text="Sem mensalidade. Um serviço aprovado já paga a licença."
          />
          <div className="reveal relative mx-auto mt-14 max-w-md">
            <div
              className="absolute -inset-px -z-0 rounded-[1.6rem] bg-gradient-to-b from-brand-400 to-cyan-300 opacity-70 blur-sm"
              aria-hidden="true"
            />
            <div className="relative rounded-3xl bg-white p-8 shadow-xl">
              <p className="text-sm font-medium text-brand-700">
                Licença da loja
              </p>
              <p className="mt-3 flex items-baseline gap-2">
                <span className="text-5xl font-semibold tracking-tight text-slate-900">
                  {formatMoney(OFERTA.priceCents)}
                </span>
                <span className="text-slate-500">pagamento único</span>
              </p>
              <ul className="mt-8 space-y-3 text-slate-700">
                {OFERTA.includes.map((item) => (
                  <li key={item} className="flex gap-3">
                    <Check className="mt-0.5 shrink-0 text-brand-600" />
                    {item}
                  </li>
                ))}
              </ul>
              {buyHref ? (
                <a
                  href={buyHref}
                  className="mt-8 flex min-h-12 w-full items-center justify-center rounded-full bg-brand-700 font-medium text-white transition hover:bg-brand-800"
                >
                  Comprar pelo WhatsApp
                </a>
              ) : (
                <p className="mt-8 flex min-h-12 w-full items-center justify-center rounded-full bg-slate-100 text-sm font-medium text-slate-500">
                  Vendas abrem em breve
                </p>
              )}
              <p className="mt-4 text-center text-sm text-slate-500">
                Depois do pagamento você recebe o link de download já com os
                dados da sua loja.
              </p>
            </div>
          </div>
        </div>
      </section>

      {/* ---------- Dúvidas ---------- */}
      <section
        id="duvidas"
        className="mx-auto max-w-3xl scroll-mt-20 px-4 py-24 sm:py-32"
      >
        <SectionHead eyebrow="Dúvidas" title="Perguntas frequentes" />
        <div className="mt-12 divide-y divide-slate-200 border-y border-slate-200">
          {FAQ.map(([q, a]) => (
            <details key={q} className="group py-5">
              <summary className="flex cursor-pointer list-none items-center justify-between gap-4 font-medium text-slate-900">
                {q}
                <span className="flex size-7 shrink-0 items-center justify-center rounded-full border border-slate-200 text-slate-500 transition group-open:rotate-45">
                  +
                </span>
              </summary>
              <p className="mt-3 pr-10 text-slate-600">{a}</p>
            </details>
          ))}
        </div>
      </section>

      {/* ---------- Chamada final ---------- */}
      <section className="px-4 pb-24">
        <div className="reveal relative isolate mx-auto max-w-6xl overflow-hidden rounded-3xl bg-brand-900 px-6 py-16 text-center text-white sm:px-16">
          <div
            className="absolute -top-24 left-1/2 -z-10 h-72 w-[40rem] -translate-x-1/2 rounded-full bg-cyan-400/25 blur-3xl"
            aria-hidden="true"
          />
          <h2 className="text-3xl font-semibold tracking-tight text-balance sm:text-4xl">
            Mostre o defeito. Feche o serviço.
          </h2>
          <p className="mx-auto mt-4 max-w-xl text-brand-100">
            Veja como o seu cliente recebe o laudo, do jeito que ele abre no
            celular.
          </p>
          <div className="mt-8 flex flex-wrap justify-center gap-3">
            <Link
              href="/exemplo"
              className="inline-flex min-h-12 items-center rounded-full bg-white px-6 font-medium text-brand-900 transition hover:bg-brand-50"
            >
              Ver laudo de exemplo
            </Link>
            <a
              href="#preco"
              className="inline-flex min-h-12 items-center rounded-full border border-white/25 px-6 font-medium transition hover:bg-white/10"
            >
              Ver preço
            </a>
          </div>
        </div>
      </section>

      <footer className="border-t border-slate-200">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-4 px-4 py-8 text-sm text-slate-500">
          <Logo />
          <p>
            © {new Date().getFullYear()} LaudoPC. Laudo técnico de computador
            para assistências.
          </p>
          <Link href="/login" className="hover:text-slate-900">
            Acesso da loja
          </Link>
        </div>
      </footer>
    </main>
  );
}

const FAQ: [string, string][] = [
  [
    "Precisa instalar alguma coisa no computador do cliente?",
    "Não. O LaudoPC roda direto do pendrive e não deixa nada instalado.",
  ],
  [
    "Em quais versões do Windows funciona?",
    "Do Windows 7 SP1 ao Windows 11. No Windows 10 e 11 abre direto; no 7 e no 8.1 pode ser preciso instalar antes o .NET Framework 4.6.2, que é gratuito da Microsoft.",
  ],
  [
    "O programa altera algo no computador?",
    "Não. Ele só lê informações do hardware e do Windows. Nada é apagado, instalado ou configurado.",
  ],
  [
    "Precisa de internet?",
    "Não para analisar e gerar o laudo. A internet só é usada para enviar o link do laudo para o celular do cliente.",
  ],
  [
    "O cliente precisa baixar aplicativo?",
    "Não. O laudo abre no navegador do celular pelo link ou pelo QR code e fica disponível por 30 dias.",
  ],
  [
    "Quanto tempo leva a análise?",
    "Cerca de dois minutos, incluindo um minuto de teste de carga. Se alguma etapa demorar demais, ela é pulada e o laudo sai mesmo assim.",
  ],
  [
    "Posso usar em vários computadores e pendrives?",
    "Sim. A licença é da loja, sem limite de computadores, pendrives ou técnicos.",
  ],
];

function SectionHead({
  eyebrow,
  title,
  text,
}: {
  eyebrow: string;
  title: string;
  text?: string;
}) {
  return (
    <div className="reveal mx-auto max-w-2xl text-center">
      <p className="text-sm font-medium text-brand-600">{eyebrow}</p>
      <h2 className="mt-3 text-3xl font-semibold tracking-tight text-balance text-slate-900 sm:text-4xl">
        {title}
      </h2>
      {text && (
        <p className="mt-4 text-lg text-pretty text-slate-600">{text}</p>
      )}
    </div>
  );
}

function Feature({
  title,
  text,
  soon = false,
  className = "",
  children,
}: {
  title: string;
  text: string;
  soon?: boolean;
  className?: string;
  children?: ReactNode;
}) {
  return (
    <div
      className={`reveal flex flex-col gap-5 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm transition hover:shadow-md ${className}`}
    >
      <div>
        <h3 className="font-semibold text-slate-900">
          {title}
          {soon && <Soon />}
        </h3>
        <p className="mt-1.5 text-slate-600">{text}</p>
      </div>
      {children && <div className="mt-auto">{children}</div>}
    </div>
  );
}

function Soon() {
  return (
    <span className="ml-2 inline-block rounded-full bg-brand-50 px-2 py-0.5 align-middle text-xs font-medium text-brand-700 ring-1 ring-brand-100">
      em breve
    </span>
  );
}

function Check({ className = "" }: { className?: string }) {
  return (
    <svg
      viewBox="0 0 20 20"
      fill="none"
      aria-hidden="true"
      className={`size-5 ${className}`}
    >
      <path
        d="m5 10.5 3.2 3L15 6.5"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}

function Arrow() {
  return (
    <svg viewBox="0 0 20 20" fill="none" aria-hidden="true" className="size-4">
      <path
        d="M4 10h12m-4-4 4 4-4 4"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  );
}
