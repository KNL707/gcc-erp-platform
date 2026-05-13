# Copilot Instructions

## Project Guidelines
- The project uses Aspire for service defaults. The API and Web projects have different architectural responsibilities: API handles backend operations with full DI including MassTransit and database contexts, while Web is a Blazor Server frontend that should not register backend infrastructure like multitenancy or bounded context DbContexts.