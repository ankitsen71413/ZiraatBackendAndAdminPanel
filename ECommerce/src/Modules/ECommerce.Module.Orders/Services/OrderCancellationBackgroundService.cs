using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ECommerce.Infrastructure.Data;
using ECommerce.Module.Orders.Events;
using ECommerce.Module.Orders.Models;

namespace ECommerce.Module.Orders.Services
{
    public class OrderCancellationBackgroundService : BackgroundService
    {
        private readonly long SystemUserId = 2;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger _logger;

        public OrderCancellationBackgroundService(IServiceProvider serviceProvider, ILogger<OrderCancellationBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected async override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("OrderCancellationBackgroundService is starting.");
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    _logger.LogInformation("OrderCancellationBackgroundService is working.");
                    await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);

                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var orderRepository = scope.ServiceProvider.GetRequiredService<IRepository<Order>>();
                        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
                        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
                        await CancelFailedPaymentOrders(orderRepository, orderService, mediator, stoppingToken);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while canceling failed payment orders.");
                }
            }
        }

        private async Task CancelFailedPaymentOrders(IRepository<Order> orderRepository, IOrderService orderService, IMediator mediator, CancellationToken stoppingToken)
        {
            var durationToCancel = DateTimeOffset.Now.AddMinutes(-5);
            var failedPaymentOrders = await orderRepository.Query().Where(x =>
                (x.OrderStatus == OrderStatus.PendingPayment || x.OrderStatus == OrderStatus.PaymentFailed)
                && x.LatestUpdatedOn < durationToCancel).ToListAsync(stoppingToken);

            foreach (var order in failedPaymentOrders)
            {
                orderService.CancelOrder(order);
                var orderStatusChanged = new OrderChanged
                {
                    OrderId = order.Id,
                    OldStatus = OrderStatus.PendingPayment,
                    NewStatus = OrderStatus.Canceled,
                    UserId = SystemUserId,
                    Order = order,
                    Note = "System canceled"
                };

                await mediator.Publish(orderStatusChanged, stoppingToken);
                await orderRepository.SaveChangesAsync();
            }
        }
    }
}
