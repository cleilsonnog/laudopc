import { z } from "zod";

// Tabela de preços da loja. Cada serviço pode ter um "gatilho": o programa sugere o serviço no orçamento
// quando o diagnóstico encontra aquele problema. O técnico confere preço e itens antes de mostrar ao cliente.
// Os códigos são os mesmos do programa (agente/LaudoPC/Core/Orcamento.cs).
export const SUGGESTION_CODES = ["DISCO_TROCA", "SSD", "ESPACO", "MEMORIA", "BATERIA", "SISTEMA", "LIMPEZA", "TECLADO", "VIDEO"] as const;
export type SuggestionCode = (typeof SUGGESTION_CODES)[number];

export const SUGGESTIONS: Record<SuggestionCode, { when: string; title: string; benefit: string }> = {
  DISCO_TROCA: {
    when: "Disco com defeito ou desgastado",
    title: "Troca do disco por SSD + cópia dos arquivos",
    benefit: "Arquivos protegidos e computador mais rápido.",
  },
  SSD: {
    when: "Windows instalado num HD (sem defeito)",
    title: "Troca do HD por SSD, com cópia do sistema e arquivos",
    benefit: "Liga e abre programas muito mais rápido.",
  },
  ESPACO: {
    when: "Pouco espaço livre no disco",
    title: "Limpeza e organização do disco",
    benefit: "Windows mais leve e atualizações funcionando.",
  },
  MEMORIA: {
    when: "Pouca memória RAM",
    title: "Aumento de memória RAM",
    benefit: "Mais programas abertos sem travar.",
  },
  BATERIA: {
    when: "Bateria gasta ou não encontrada",
    title: "Troca da bateria",
    benefit: "Volta a durar longe da tomada.",
  },
  SISTEMA: {
    when: "Telas azuis ou erros do Windows",
    title: "Revisão do sistema e drivers",
    benefit: "Menos travamentos e telas azuis.",
  },
  LIMPEZA: {
    when: "Superaquecimento ou desligamentos sem aviso",
    title: "Limpeza interna e troca da pasta térmica",
    benefit: "Menos calor, menos barulho e menos desligamentos.",
  },
  TECLADO: {
    when: "Teclas com defeito no teste do teclado",
    title: "Troca do teclado",
    benefit: "Todas as teclas funcionando de novo.",
  },
  VIDEO: {
    when: "Placa de vídeo com falhas, sem driver ou quente",
    title: "Revisão da placa de vídeo (limpeza, driver e teste)",
    benefit: "Imagem estável, sem a tela piscar ou travar.",
  },
};

// "420", "420,00", "R$ 1.234,56" → centavos.
export function parsePriceCents(raw: string): number | null {
  const v = raw.replace(/R\$|\s/g, "");
  if (!/^\d{1,3}(\.\d{3})*(,\d{1,2})?$|^\d+(,\d{1,2})?$/.test(v)) return null;
  const [int, dec = ""] = v.replace(/\./g, "").split(",");
  return Number(int) * 100 + Number(dec.padEnd(2, "0"));
}

export const MAX_SERVICES = 100;

export const serviceSchema = z.object({
  title: z.string().trim().min(2, "Informe o serviço").max(120),
  price: z
    .string()
    .transform((v, ctx) => {
      const cents = parsePriceCents(v);
      if (cents === null || cents > 100_000_000) {
        ctx.addIssue({ code: "custom", message: "Use um valor como 420 ou 1.250,00" });
        return z.NEVER;
      }
      return cents;
    }),
  code: z
    .string()
    .transform((v) => v || null)
    .pipe(z.enum(SUGGESTION_CODES).nullable()),
  benefit: z
    .string()
    .trim()
    .max(400, "Máximo de 400 caracteres")
    .transform((v) => v || null),
});
