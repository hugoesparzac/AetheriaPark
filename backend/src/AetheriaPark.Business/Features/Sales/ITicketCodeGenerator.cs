namespace AetheriaPark.Business.Features.Sales;

public interface ITicketCodeGenerator
{
    string Generate(DateOnly parkDate);
}
