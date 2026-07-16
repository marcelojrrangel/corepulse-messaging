# Plano de Revisão Total do Projeto

## Objetivo
Revisar todo o código-fonte do CorePulse para identificar problemas de arquitetura, segurança, performance e qualidade antes da versão 1.0.

## Escopo

### 1. Revisão de Arquitetura
- **Acoplamento**: projetos dependem apenas do que devem?
- **SPIs**: interfaces de transporte estão estáveis para terceiros?
- **Pipeline**: filters são compostos corretamente?

### 2. Revisão de Código
- **God Classes**: MessageBus, ConsumerHost - estão grandes demais?
- **Duplicação**: há código repetido entre RabbitMQ e Kafka?
- **Reflection**: uso excessivo de MakeGenericMethod/MakeGenericType?

### 3. Revisão de Erros
- **Exceptions engolidas**: catch vazios ou sem tratamento
- **Null safety**: nullable reference types corretos?
- **Logging**: erros importantes estão sendo logados?

### 4. Revisão de Testes
- **Cobertura**: áreas sem teste (Dashboard, CLI, Kafka paths)
- **Testes frágeis**: testes que dependem de ordem ou estado global
- **Integration vs Unit**: separação adequada?

### 5. Revisão de Documentação
- **READMEs**: todos os projetos têm?
- **Comentários XML**: APIs públicas documentadas?
- **DocFX**: site reflete o código atual?

## Metodologia
1. Cada agente revisa uma área (arquitetura, código, testes, docs)
2. Issues são registradas em `docs/review-issues.md`
3. Priorização: P0 (bloqueante), P1 (importante), P2 (melhoria)
4. Plano de correção com sprints

## Entregáveis
- `docs/review-issues.md` — issues encontradas
- `docs/review-plan.md` — este plano
- Pull requests com correções
