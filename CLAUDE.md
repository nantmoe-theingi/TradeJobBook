# TradeJobbook – Project Instructions

## 1. Project Overview

TradeJobbook is a Field Service and Technician Management Platform designed for small plumbing and electrical businesses in Auckland, New Zealand.

The initial target business is a small trade services company with:
- 1 Business Owner
- 1 Administrator
- 4 Technicians
- Approximately 20–30 service requests per week

The platform aims to replace disconnected spreadsheets, phone calls, text messages and paper-based processes with one centralised system.

## 2. Technology Stack

### Backend
- C#
- ASP.NET Core Web API
- .NET 8 or 10 LTS
- Entity Framework Core
- PostgreSQL
- ASP.NET Core Identity
- JWT authentication
- xUnit for automated backend testing

### Frontend
- React
- TypeScript
- HTML and CSS

### Development Tools
- Visual Studio Code
- Claude Code
- Git and GitHub
- Docker
- Postman

### Future Deployment
- Cheapest or Free Cloud Server or Testing on Microsoft Azure
- GitHub Actions for CI/CD

## 3. Architecture

Use Clean Architecture principles with a Modular Monolith approach.

Keep responsibilities separated into:
- Domain
- Application
- Infrastructure
- API / Presentation

Do not introduce microservices into the initial MVP.

Keep business logic out of controllers and avoid unnecessary dependencies between layers.

## 4. MVP User Roles

1. Business Owner
2. Administrator
3. Technician

Customer self-service functionality is outside the initial MVP scope.

## 5. Core Business Modules

The planned modules include:

1. Customer Management
2. Property Management
3. Service Request Management
4. Work Order Management
5. Technician Management
6. Job Scheduling
7. Job Costing and Profitability
8. Property and Equipment Service History

Develop these modules incrementally. Do not attempt to build everything at once.

## 6. Trade Types

The system initially supports:

- Plumbing
- Electrical

Service categories must be configurable and linked to their respective trade types.

## 7. Initial Development Scenario

Start with Scenario 1: Customer Submits a Service Request.

The initial workflow includes:

1. Find or register a customer.
2. Select or register the customer's property.
3. Select a trade type.
4. Select a service category.
5. Enter the request title and description.
6. Set priority.
7. Optionally enter a preferred service date.
8. Optionally upload supporting photos.
9. Save the service request.
10. Generate a unique service request reference.

For the MVP, administrators enter requests received through phone or email. Do not build a customer self-service portal yet.

## 8. Database Principles

Use PostgreSQL with Entity Framework Core.

The initial database entities are:

- Customer
- Property
- TradeType
- ServiceCategory
- ServiceRequest
- ServiceRequestAttachment

Use UUID primary keys for business entities unless there is a clear technical reason otherwise.

Use appropriate foreign keys, unique constraints, indexes and validation rules.

Store uploaded file metadata in PostgreSQL, not the actual image files.

Use a safe and reliable approach for generating unique service request numbers. Never generate sequential numbers using COUNT(*) + 1.

## 9. Coding Standards

- Write clean, readable and maintainable code.
- Follow SOLID principles where appropriate.
- Use asynchronous programming for database and I/O operations.
- Use dependency injection.
- Apply DTOs for API request and response models.
- Validate incoming data on the backend.
- Handle exceptions consistently.
- Avoid unnecessary abstractions and overengineering.
- Use meaningful class, method and variable names.
- Do not duplicate business logic.
- Never store passwords or secrets in source code.

## 10. Testing Requirements

Use xUnit for backend unit and integration tests.

Write tests for:
- Business rules
- Input validation
- Database operations
- API endpoints
- Error handling
- Important edge cases

Do not consider a feature complete just because the code compiles.

## 11. How Claude Code Should Work

Follow these rules throughout development:

1. Understand the existing project structure before making changes.
2. Work on one clearly defined task at a time.
3. Explain the proposed approach before making significant changes.
4. Do not create unnecessary files or packages.
5. Do not modify unrelated code.
6. Ask before introducing major architectural or technology changes.
7. Explain important implementation decisions in plain English.
8. Run relevant tests after implementation.
9. Report files created or modified and any outstanding issues.
10. Do not claim a task is complete unless it has been verified.

## 12. Development Approach

Build the project incrementally.

For each feature:

1. Understand the business requirement.
2. Review the database design.
3. Implement the backend.
4. Add validation and tests.
5. Verify API behaviour.
6. Integrate the frontend.
7. Test the complete workflow.
8. Update documentation.

Do not generate the entire application in one prompt.

Prioritise correctness, maintainability, security and practical business value over unnecessary complexity.