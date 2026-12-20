using LiteOrm.Demo.Data;
using LiteOrm.Demo.Models;
using LiteOrm.Demo.Services;

namespace LiteOrm.Demo.Endpoints;

public static class DemoEndpoints
{
    public static IEndpointRouteBuilder MapDemoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var demo = endpoints.MapGroup("/api/demo");

        demo.MapGet("/overview", async (DemoLabService labs, CancellationToken ct) =>
            Results.Ok(await labs.GetOverviewAsync(ct)));

        demo.MapGet("/labs", () => Results.Ok(DemoLabService.Labs));

        demo.MapPost("/labs/{key}/run", async (string key, DemoLabService labs, CancellationToken ct) =>
        {
            var result = await labs.RunLabAsync(key, ct);
            return Results.Ok(result);
        });

        demo.MapGet("/orders", async (string? keyword, int? status, int? skip, int? take, DemoLabService labs, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await labs.QueryOrdersAsync(keyword, status, skip ?? 0, take ?? 20, ct));
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        demo.MapPost("/orders", async (CreateOrderRequest request, IDemoBusinessService business, CancellationToken ct) =>
        {
            try
            {
                var order = await business.CreateOrderAsync(
                    request.CustomerName,
                    request.ProductName,
                    request.Quantity,
                    request.UnitPrice,
                    request.Note,
                    ct);
                return Results.Ok(new { success = true, order });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        demo.MapPost("/orders/{orderNo}/advance", async (string orderNo, AdvanceOrderRequest request, IDemoBusinessService business, CancellationToken ct) =>
        {
            try
            {
                var order = await business.AdvanceOrderAsync(orderNo, request.TargetStatus, ct);
                return Results.Ok(new { success = true, order });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        demo.MapDelete("/orders/{id:long}", async (long id, IDemoOrderService orders, CancellationToken ct) =>
        {
            try
            {
                var deleted = await orders.DeleteIDAsync(id, cancellationToken: ct);
                return Results.Ok(new { success = deleted });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        demo.MapGet("/users", async (string? keyword, DemoLabService labs, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await labs.QueryUsersAsync(keyword, ct));
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        demo.MapGet("/sales", async (string? month, DemoLabService labs, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await labs.QuerySalesAsync(month, ct));
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        demo.MapPost("/reset", async (DemoDataSeeder seeder, CancellationToken ct) =>
        {
            try
            {
                await seeder.ResetAsync(ct);
                return Results.Ok(new { success = true, message = "演示数据已重置并重新写入种子数据。" });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        return endpoints;
    }
}
