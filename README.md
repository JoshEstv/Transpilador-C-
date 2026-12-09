# Transpilador C# → Go

Transpilador de um subconjunto estruturado da linguagem **C#** para **Go (Golang)**, implementado em **C# (.NET 8)** utilizando a abordagem descendente (*Top-Down*) com analisador léxico manual, analisador sintático descendente recursivo (*Recursive Descent Parser*), construção de Árvore Sintática Abstrata (AST) e gerador de código com tabela de símbolos.

* **Linguagem de origem:** C# (`.cs`)
* **Linguagem de destino:** Go (`.go`)
* **Linguagem de implementação:** C# (.NET 8)


---

## 1. Justificativa

A migração e a interoperabilidade entre **C#** e **Go** respondem a necessidades reais na engenharia de software voltada à computação em nuvem (*cloud-native*):

* **Binários nativos e portabilidade:** Aplicações C# dependem tradicionalmente do runtime .NET (CLR), enquanto Go compila diretamente para um único executável estático, facilitando a distribuição de ferramentas de linha de comando (CLIs) e utilitários multiplataforma.
* **Eficiência em ambientes distribuídos:** Em microsserviços, contêineres (Docker/Kubernetes) e arquiteturas *serverless*, programas Go apresentam menor consumo base de memória e tempo de inicialização (*cold start*) reduzido.
* **Relevância no estudo de compiladores:** Embora ambas as linguagens sejam estaticamente tipadas e tenham sintaxe derivada da família C, existem divergências estruturais que exigem tradução sintática e semântica cuidadosa:
  * Inversão da ordem de declaração de tipos (`int x = 10;` em C# → `var x int = 10` em Go);
  * Ausência de laço `while` em Go (convertido para `for condicao { ... }`);
  * Necessidade de declaração curta (`:=`) no inicializador do `for` em Go;
  * Suporte a **argumentos nomeados fora de ordem** em C# (`CalcularBonus(percentual: 15, salario: 2000)`), que não existe nativamente em Go e é resolvido estaticamente pelo transpilador via tabela de assinaturas;
  * Conversão explícita na concatenação entre `string` e valores numéricos/booleanos (`fmt.Sprint(...)`) e inclusão estrita apenas dos pacotes `import` efetivamente usados.

---

## 2. Recursos e Comandos Suportados

- [x] Declaração e atribuição de variáveis (`int`, `double`, `float`, `string`, `bool` e inferência com `var`)
- [x] Entrada e saída padrão (`Console.Write`, `Console.WriteLine`, `Console.ReadLine`, `int.Parse`, `double.Parse`, `float.Parse`)
- [x] Expressões aritméticas com as 4 operações (`+`, `-`, `*`, `/`) e resto (`%`), respeitando precedência e parênteses
- [x] Expressões lógicas com **E** (`&&`), **OU** (`||`) e **NÃO** (`!`), além de operadores relacionais (`==`, `!=`, `<`, `<=`, `>`, `>=`)
- [x] Comandos condicionais (`if`, `else if`, `else`)
- [x] Comandos de repetição (`while` e `for`, incluindo operadores `++` e `--`)
- [x] Declaração e chamada de funções com parâmetros **posicionais** e **nomeados** (inclusive fora de ordem) e retorno de valores (`return`)
- [x] Comentários de linha (`// ...`) e de bloco (`/* ... */`)

---

## 3. Arquitetura e Estrutura do Projeto

O pipeline de transpilação é dividido em três fases desacopladas:

1. **Análise Léxica (`Lexer.cs`):** Percorre o código-fonte em C#, descarta espaços/comentários e produz uma lista sequencial de tokens com controle de linha e coluna para diagnóstico de erros.
2. **Análise Sintática (`Parser.cs` + `AstNodes.cs`):** Implementa um analisador descendente recursivo que valida a estrutura conforme a gramática EBNF e constrói a Árvore Sintática Abstrata (AST).
3. **Geração de Código (`GoCodeGenerator.cs`):** Percorre a AST em duas passadas lógicas — primeiro indexa assinaturas de funções (para resolução de argumentos nomeados), depois emite o código Go formatado com escopos de variáveis, funções auxiliares de leitura/conversão e `imports` mínimos necessários.

```text
TranspiladorCsGo/
├── TranspiladorCsGo.csproj
├── README.md
├── src/
│   ├── Token.cs            # Enum TokenType, record Token e exceções
│   ├── Lexer.cs            # Analisador léxico manual
│   ├── AstNodes.cs         # Definição dos nós da AST
│   ├── Parser.cs           # Analisador sintático descendente recursivo
│   ├── GoCodeGenerator.cs  # Gerador de código Go + tabela de símbolos
│   └── Program.cs          # Interface de linha de comando (CLI)
└── examples/
    └── exemplo.cs          # Programa C# completo de demonstração
```

---

## 4. Análise Léxica — Tokens Suportados

| Categoria | Tokens (`TokenType`) | Lexemas / Expressão Regular | Exemplos |
| :--- | :--- | :--- | :--- |
| **Palavras Reservadas** | `Using`, `Class`, `Public`, `Private`, `Static`, `Void`, `Int`, `Double`, `Float`, `String`, `Bool`, `Var`, `If`, `Else`, `While`, `For`, `Return` | Palavras-chave exatas da linguagem C# | `static`, `if`, `for`, `return` |
| **Literais Numéricos** | `IntLit`, `FloatLit` | `[0-9]+` e `[0-9]+\.[0-9]+` | `42`, `3.14` |
| **Literais Textuais** | `StringLit
