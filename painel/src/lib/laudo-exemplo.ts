import type { Laudo } from "./laudo-schema";

// Laudo de demonstração da página /exemplo (textos gerados pelo programa a partir de leituras simuladas,
// ver agente/Exemplo). Loja e cliente são fictícios.
export const LAUDO_EXEMPLO: Laudo = {
  "version": 1,
  "agentVersion": "0.2.0",
  "generatedAt": "2026-11-29T14:30:00-03:00",
  "service": {
    "customerName": "Cliente de exemplo",
    "customerPhone": null,
    "osNumber": "1042",
    "technician": "Carlos",
    "complaint": "Notebook muito lento e desligando sozinho.\nÀs vezes aparece tela azul."
  },
  "computer": {
    "name": "NOTE-MARIA",
    "kind": "NOTEBOOK",
    "manufacturer": "Dell",
    "model": "Inspiron 15 3520",
    "serial": "7XK2QH3",
    "os": "Windows 11 Home 23H2 (64 bits)",
    "osInstalledAt": "2022-03-14T10:00:00-03:00",
    "cpu": "Intel Core i5-1135G7 @ 2.40GHz (4 núcleos, 8 threads)",
    "ramMb": 3956,
    "gpu": [
      "Intel Iris Xe Graphics"
    ],
    "disks": [
      "HD 1 TB ST1000LM035-1RK172 (SATA)"
    ]
  },
  "checks": [
    {
      "id": "disco-1",
      "title": "Disco (HD) 1 TB",
      "status": "CRITICO",
      "summary": "O disco tem setores danificados que não puderam ser recuperados; arquivos podem se perder. O disco já trocou muitos setores danificados pela reserva e está se desgastando. O Windows mostra um alerta de saúde para este disco.",
      "details": [
        {
          "label": "Modelo",
          "value": "ST1000LM035-1RK172"
        },
        {
          "label": "Tipo e conexão",
          "value": "HD SATA"
        },
        {
          "label": "Capacidade",
          "value": "1 TB"
        },
        {
          "label": "Partições",
          "value": "C: (Windows)"
        },
        {
          "label": "Saúde (SMART)",
          "value": "Sem alerta de falha"
        },
        {
          "label": "Saúde segundo o Windows",
          "value": "Alerta"
        },
        {
          "label": "Setores realocados",
          "value": "184"
        },
        {
          "label": "Setores pendentes",
          "value": "12"
        },
        {
          "label": "Setores irrecuperáveis",
          "value": "0"
        },
        {
          "label": "Temperatura",
          "value": "46 °C"
        },
        {
          "label": "Tempo ligado",
          "value": "11.240 h (≈ 468 dias)"
        }
      ],
      "recommendation": "Fazer cópia de segurança dos arquivos o quanto antes e trocar o disco, de preferência por um SSD."
    },
    {
      "id": "espaco",
      "title": "Espaço livre no disco",
      "status": "ATENCAO",
      "summary": "A unidade do Windows (C:) está ficando cheia: 28,9 GB livres (3%).",
      "details": [
        {
          "label": "C: (Windows)",
          "value": "28,9 GB livres de 930 GB (3%)"
        }
      ],
      "recommendation": "Liberar espaço ou planejar um disco maior; pouco espaço deixa o Windows lento e atrapalha as atualizações."
    },
    {
      "id": "memoria",
      "title": "Memória RAM",
      "status": "ATENCAO",
      "summary": "4 GB de memória é pouco para o Windows 11; o computador fica lento com navegador e vários programas abertos.",
      "details": [
        {
          "label": "Total instalado",
          "value": "4 GB"
        },
        {
          "label": "Em uso agora",
          "value": "89%"
        },
        {
          "label": "Pentes",
          "value": "1 de 2 encaixes usados"
        },
        {
          "label": "Pente 1 (DIMM A)",
          "value": "4 GB · DDR4 · 3200 MHz · Samsung · M471A5244CB0-CWE"
        }
      ],
      "recommendation": "Adicionar um pente de memória (há encaixe livre) para chegar a 8 GB ou mais."
    },
    {
      "id": "bateria",
      "title": "Bateria",
      "status": "ATENCAO",
      "summary": "A bateria guarda 61% da carga original.",
      "details": [
        {
          "label": "Saúde",
          "value": "61% da capacidade original"
        },
        {
          "label": "Modelo",
          "value": "DELL 1VX1H"
        },
        {
          "label": "Tipo",
          "value": "Íon de lítio"
        },
        {
          "label": "Capacidade original",
          "value": "42.000 mWh"
        },
        {
          "label": "Capacidade atual (carga total)",
          "value": "25.620 mWh"
        },
        {
          "label": "Ciclos de carga",
          "value": "412"
        },
        {
          "label": "Carga agora",
          "value": "87% (na tomada)"
        }
      ],
      "recommendation": "A bateria já perdeu parte da capacidade; a troca pode ser planejada."
    },
    {
      "id": "eventos",
      "title": "Travamentos e erros (30 dias)",
      "status": "CRITICO",
      "summary": "O computador teve 3 telas azuis (travamentos graves). O Windows registrou falhas de leitura no disco. O computador desligou sem aviso 5 vezes.",
      "details": [
        {
          "label": "Período analisado",
          "value": "Últimos 30 dias"
        },
        {
          "label": "Telas azuis",
          "value": "3: CRITICAL_PROCESS_DIED, SYSTEM_THREAD_EXCEPTION_NOT_HANDLED, KERNEL_DATA_INPAGE_ERROR"
        },
        {
          "label": "Última tela azul",
          "value": "25/11/2026 às 09:40"
        },
        {
          "label": "Desligamentos inesperados",
          "value": "5"
        },
        {
          "label": "Último desligamento inesperado",
          "value": "27/11/2026 às 19:12"
        },
        {
          "label": "Erros de leitura do disco",
          "value": "3"
        },
        {
          "label": "Disco demorou a responder",
          "value": "7 vezes"
        }
      ],
      "recommendation": "Verificar o disco e os cabos; o tipo de erro indica falha ao ler o disco."
    }
  ],
  "budget": {
    "items": [
      {
        "priority": "URGENTE",
        "title": "SSD 480 GB no lugar do HD + cópia dos arquivos",
        "reason": "O HD tem setores danificados e pode parar a qualquer momento.",
        "benefit": "Arquivos protegidos e Windows ligando em segundos.",
        "priceCents": 42000,
        "removedAtStore": false
      },
      {
        "priority": "RECOMENDADO",
        "title": "Memória: mais 8 GB (fica com 12 GB)",
        "reason": "4 GB é pouco para o Windows 11.",
        "benefit": "Navegador e programas abertos sem travar.",
        "priceCents": 21000,
        "removedAtStore": false
      },
      {
        "priority": "PLANO",
        "title": "Bateria nova",
        "reason": "Guarda 61% da carga original.",
        "benefit": "Volta a durar como nova longe da tomada.",
        "priceCents": 38000,
        "removedAtStore": false
      },
      {
        "priority": "OPCIONAL",
        "title": "Limpeza interna e pasta térmica",
        "reason": null,
        "benefit": "Menos calor e menos barulho.",
        "priceCents": 12000,
        "removedAtStore": true
      }
    ],
    "note": "Orçamento válido por 7 dias. Pix ou até 3× no cartão."
  }
};

export const LOJA_EXEMPLO = {
  name: "Sua Loja de Informática",
  city: "Sua cidade - UF",
  whatsapp: null,
  footerNote: "Aqui vai o texto da sua loja: garantia, horário, endereço.",
};

export const ITENS_EXEMPLO = LAUDO_EXEMPLO.budget.items.map((item, i) => ({
  id: String(i),
  priority: item.priority,
  title: item.title,
  reason: item.reason ?? null,
  benefit: item.benefit ?? null,
  priceCents: item.priceCents,
  status: item.removedAtStore ? ("REMOVIDO_LOJA" as const) : ("PROPOSTO" as const),
}));
