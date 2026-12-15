using Bookings.Api.Contracts.Requests;
using Bookings.Api.Realtime;
using Bookings.Application.Features.Bookings.CancelBooking;
using Bookings.Application.Features.Bookings.ConfirmBooking;
using Bookings.Application.Features.Bookings.CreateBooking;
using Bookings.Application.Features.Bookings.GetBookingById;
using Bookings.Application.Models.Bookings;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Bookings.Api.Controllers;

[ApiController]
[Route("api/bookings")]
public sealed class BookingsController(ISender sender, BookingChanges changes) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingRequest request, CancellationToken ct)
    {
        var booking = await sender.Send(new CreateBookingCommand(request.ResourceId, request.Customer, request.Start, request.End), ct);
        await changes.PublishAsync(booking.Id);
        return CreatedAtAction(nameof(GetById), new { id = booking.Id }, booking);
    }

    [HttpGet]
    [ProducesResponseType<BookingPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BookingPage>> List([FromQuery] BookingListRequest request, CancellationToken ct) =>
        Ok(await sender.Send(request.ToQuery(), ct));

    [HttpGet("{id}")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDto>> GetById(Guid id, CancellationToken ct) =>
        Ok(await sender.Send(new GetBookingByIdQuery(id), ct));

    [HttpPost("{id}/confirm")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<BookingDto>> Confirm(Guid id, CancellationToken ct)
    {
        var booking = await sender.Send(new ConfirmBookingCommand(id), ct);
        await changes.PublishAsync(booking.Id);
        return Ok(booking);
    }

    [HttpPost("{id}/cancel")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<BookingDto>> Cancel(Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelBookingRequest? request, CancellationToken ct)
    {
        var booking = await sender.Send(new CancelBookingCommand(id, request?.Reason), ct);
        await changes.PublishAsync(booking.Id);
        return Ok(booking);
    }
}
