using Bookings.Domain.ValueObjects;
using FluentValidation;

namespace Bookings.Application.Features.Bookings.CreateBooking;

public sealed class CreateBookingValidator : AbstractValidator<CreateBookingCommand>
{
    public CreateBookingValidator(TimeProvider clock)
    {
        RuleFor(x => x.ResourceId).NotEmpty().WithMessage("El recurso es obligatorio.").OverridePropertyName("resourceId");
        RuleFor(x => x.Customer == null ? null : x.Customer.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= Customer.MaxNameLength)
            .WithMessage("El nombre debe tener entre 1 y 100 caracteres.").OverridePropertyName("customer.name");
        RuleFor(x => x.Customer == null ? null : x.Customer.Email)
            .Must(Email.IsValid).WithMessage("El email no es válido.").OverridePropertyName("customer.email");
        RuleFor(x => x.Start)
            .Must(date => date is { } start && DateRange.Normalize(start) > DateRange.Normalize(clock.GetUtcNow()))
            .WithMessage("El inicio debe ser futuro.").OverridePropertyName("start");
        RuleFor(x => x.End).Must((command, date) => date is { } end &&
            (command.Start is not { } start || DateRange.Normalize(start) < DateRange.Normalize(end)))
            .WithMessage("El fin debe ser posterior al inicio.").OverridePropertyName("end");
    }
}
