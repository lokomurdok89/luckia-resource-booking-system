using Bookings.Domain.ValueObjects;
using FluentValidation;

namespace Bookings.Application.Features.Bookings.GetBookings;

internal sealed class GetBookingsValidator : AbstractValidator<GetBookingsQuery>
{
    public GetBookingsValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).OverridePropertyName("pageSize");
        RuleFor(x => x.Page).Must((query, page) => page > 0 && (page - 1L) * query.PageSize <= int.MaxValue)
            .WithMessage("La página solicitada está fuera de rango.").OverridePropertyName("page");
        RuleFor(x => x.Sort).Must(sort => sort is "start" or "-start")
            .WithMessage("El orden debe ser start o -start.").OverridePropertyName("sort");
        RuleFor(x => x.To).Must((query, to) => query.From is not { } start || to is not { } end
            || DateRange.Normalize(start) < DateRange.Normalize(end))
            .WithMessage("El límite final debe ser posterior al inicial.").OverridePropertyName("to");
    }
}
