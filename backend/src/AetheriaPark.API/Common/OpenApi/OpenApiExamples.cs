using System.Text.Json.Nodes;

namespace AetheriaPark.API.Common.OpenApi;

internal static class OpenApiExamples
{
    public static JsonObject SignInRequest() => Parse(
        """
        {
          "username": "admin",
          "password": "Password1!"
        }
        """);

    public static JsonObject LoginResponse() => Parse(
        """
        {
          "token": "eyJhbGciOiJIUzI1NiJ9.placeholder",
          "employeeName": "Ada Lovelace",
          "role": "Admin"
        }
        """);

    public static JsonObject BuyerRequest() => Parse(
        """
        {
          "firstName": "Ana",
          "lastName": "García",
          "documentNumber": "BUY-001",
          "email": "ana@example.com",
          "phone": "555-0100"
        }
        """);

    public static JsonObject EmployeeRequest() => Parse(
        """
        {
          "firstName": "Luis",
          "lastName": "Pérez",
          "documentNumber": "EMP-001",
          "email": "luis@example.com",
          "phone": "555-0101",
          "role": "RideOperator",
          "rideIds": []
        }
        """);

    public static JsonObject RideRequest() => Parse(
        """
        {
          "name": "Montaña Rusa",
          "description": "Atracción familiar",
          "ticketPrice": 120.50,
          "isActive": true
        }
        """);

    public static JsonObject RideScheduleRequest() => Parse(
        """
        {
          "dayOfWeek": 1,
          "startTime": "09:00:00",
          "endTime": "11:00:00",
          "slotDurationMinutes": 30,
          "slotCapacity": 20
        }
        """);

    public static JsonObject SaleRequest() => Parse(
        """
        {
          "buyerId": "0190f5d0-7e5a-7f6b-8c1d-1a2b3c4d5e6f",
          "tickets": [
            {
              "rideId": "0190f5d0-8a10-7c20-9d30-2b3c4d5e6f70",
              "usageDate": "2026-12-17",
              "usageTime": "10:00:00"
            }
          ]
        }
        """);

    public static JsonObject TicketCheckInRequest() => Parse(
        """
        {
          "rideId": "0190f5d0-8a10-7c20-9d30-2b3c4d5e6f70",
          "ticketCode": "TKT-20261217-0001"
        }
        """);

    public static JsonObject DailyRevenueReportResponse() => Parse(
        """
        {
          "date": "2026-12-17",
          "netAmount": 0.00,
          "saleCount": 0
        }
        """);

    public static JsonObject TopMonthlyBuyerReportResponse() => Parse(
        """
        {
          "month": 12,
          "year": 2026,
          "buyer": null
        }
        """);

    public static JsonObject TopSellingRideReportResponse() => Parse(
        """
        {
          "ride": null
        }
        """);

    public static JsonObject ProblemDetails() => Parse(
        """
        {
          "title": "Datos inválidos",
          "status": 400,
          "detail": "Revisa los campos del formulario."
        }
        """);

    public static JsonObject ValidationProblemDetails() => Parse(
        """
        {
          "title": "Datos inválidos",
          "status": 400,
          "detail": "Revisa los campos del formulario.",
          "errors": {
            "date": [
              "La fecha es obligatoria."
            ]
          }
        }
        """);

    private static JsonObject Parse(string json) => JsonNode.Parse(json)!.AsObject();
}
