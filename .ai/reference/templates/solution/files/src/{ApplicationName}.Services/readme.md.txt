# {ApplicationName}.Services

Minimal API endpoint groups for the application. One static class per entity maps its routes, calls the CQRS handlers from `{ApplicationName}.Domains` and translates the outcome into typed HTTP results. The endpoints declare no authorization of their own. The host applies the default authorization policy and refuses to start outside Development without one (see `{ApplicationName}.Service.Api`).
