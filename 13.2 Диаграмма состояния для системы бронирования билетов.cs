using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TicketBookingSystem
{
    public enum BookingRequestState
    {
        Created,
        AwaitingPayment,
        Paid,
        Confirmed,
        Cancelled
    }

    public interface IBookingState
    {
        void SendToCustomer(BookingRequest request);
        bool ProcessPayment(BookingRequest request, decimal amount);
        bool ConfirmBooking(BookingRequest request);
        bool CancelBooking(BookingRequest request, string reason);
        bool CanExpire(BookingRequest request);
        string GetStatusDescription();
    }

    public class CreatedState : IBookingState
    {
        public void SendToCustomer(BookingRequest request)
        {
            Console.WriteLine("Отправка заявки клиенту...");
            request.ChangeState(new AwaitingPaymentState());
            request.StartPaymentTimer();
        }

        public bool ProcessPayment(BookingRequest request, decimal amount) => false;
        public bool ConfirmBooking(BookingRequest request) => false;
        public bool CancelBooking(BookingRequest request, string reason)
        {
            Console.WriteLine($"Отмена заявки на этапе создания. Причина: {reason}");
            request.ChangeState(new CancelledState());
            return true;
        }

        public bool CanExpire(BookingRequest request) => false;
        public string GetStatusDescription() => "Заявка создана";
    }

    public class AwaitingPaymentState : IBookingState
    {
        public void SendToCustomer(BookingRequest request) => 
            Console.WriteLine("Заявка уже отправлена клиенту");

        public bool ProcessPayment(BookingRequest request, decimal amount)
        {
            if (amount >= request.TotalAmount)
            {
                Console.WriteLine($"Оплата на сумму {amount:C} принята");
                if (VerifyPayment(request, amount))
                {
                    request.ChangeState(new PaidState());
                    return true;
                }
            }
            return false;
        }

        public bool ConfirmBooking(BookingRequest request) => false;
        
        public bool CancelBooking(BookingRequest request, string reason)
        {
            Console.WriteLine($"Отмена заявки в ожидании оплаты. Причина: {reason}");
            request.ChangeState(new CancelledState());
            return true;
        }

        public bool CanExpire(BookingRequest request)
        {
            if (request.CreatedAt.AddMinutes(request.PaymentTimeoutMinutes) < DateTime.Now)
            {
                Console.WriteLine("Срок оплаты истек");
                request.ChangeState(new CancelledState());
                return true;
            }
            return false;
        }

        public string GetStatusDescription() => "Ожидает оплаты";

        private bool VerifyPayment(BookingRequest request, decimal amount)
        {
            Console.WriteLine("Проверка платежа...");
            Task.Delay(1000).Wait();
            return true;
        }
    }

    public class PaidState : IBookingState
    {
        public void SendToCustomer(BookingRequest request) => 
            Console.WriteLine("Заявка уже оплачена");

        public bool ProcessPayment(BookingRequest request, decimal amount)
        {
            Console.WriteLine("Заявка уже оплачена");
            return false;
        }

        public bool ConfirmBooking(BookingRequest request)
        {
            Console.WriteLine("Подтверждение бронирования...");
            
            if (VerifyBooking(request))
            {
                request.ChangeState(new ConfirmedState());
                request.SendConfirmation();
                return true;
            }
            
            return false;
        }

        public bool CancelBooking(BookingRequest request, string reason)
        {
            Console.WriteLine($"Отмена оплаченной заявки. Причина: {reason}");
            request.ProcessRefund();
            request.ChangeState(new CancelledState());
            return true;
        }

        public bool CanExpire(BookingRequest request) => false;
        public string GetStatusDescription() => "Оплачено";

        private bool VerifyBooking(BookingRequest request)
        {
            Console.WriteLine("Проверка доступности мест...");
            Task.Delay(500).Wait();
            
            Console.WriteLine("Резервирование мест...");
            Task.Delay(500).Wait();
            
            return true;
        }
    }

    public class ConfirmedState : IBookingState
    {
        public void SendToCustomer(BookingRequest request) => 
            Console.WriteLine("Бронирование уже подтверждено");

        public bool ProcessPayment(BookingRequest request, decimal amount) => false;
        public bool ConfirmBooking(BookingRequest request) => false;
        
        public bool CancelBooking(BookingRequest request, string reason)
        {
            Console.WriteLine($"Отмена подтвержденной заявки. Причина: {reason}");
            request.ProcessRefund();
            request.ChangeState(new CancelledState());
            return true;
        }

        public bool CanExpire(BookingRequest request) => false;
        public string GetStatusDescription() => "Подтверждено";
    }

    public class CancelledState : IBookingState
    {
        public void SendToCustomer(BookingRequest request) => 
            Console.WriteLine("Заявка отменена");

        public bool ProcessPayment(BookingRequest request, decimal amount) => false;
        public bool ConfirmBooking(BookingRequest request) => false;
        public bool CancelBooking(BookingRequest request, string reason) => false;
        public bool CanExpire(BookingRequest request) => false;
        public string GetStatusDescription() => "Отменено";
    }
    public class BookingRequest
    {
        public string Id { get; private set; }
        public string CustomerEmail { get; set; }
        public string EventName { get; set; }
        public int TicketCount { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; private set; }
        public int PaymentTimeoutMinutes { get; set; } = 30;
        
        private IBookingState _currentState;
        
        public BookingRequest(string customerEmail, string eventName, int ticketCount, decimal amount)
        {
            Id = Guid.NewGuid().ToString();
            CustomerEmail = customerEmail;
            EventName = eventName;
            TicketCount = ticketCount;
            TotalAmount = amount;
            CreatedAt = DateTime.Now;
            _currentState = new CreatedState();
        }
        
        public void ChangeState(IBookingState newState)
        {
            _currentState = newState;
            Console.WriteLine($"Состояние изменено на: {_currentState.GetStatusDescription()}");
        }
        
        public void SendToCustomer()
        {
            _currentState.SendToCustomer(this);
        }
        
        public bool ProcessPayment(decimal amount)
        {
            return _currentState.ProcessPayment(this, amount);
        }
        
        public bool ConfirmBooking()
        {
            return _currentState.ConfirmBooking(this);
        }
        
        public bool CancelBooking(string reason)
        {
            return _currentState.CancelBooking(this, reason);
        }
        
        public void CheckExpiration()
        {
            if (_currentState.CanExpire(this))
            {
                Console.WriteLine("Заявка просрочена");
            }
        }
        
        public string GetCurrentStatus()
        {
            return _currentState.GetStatusDescription();
        }
        
        public void StartPaymentTimer()
        {
            Console.WriteLine($"Таймер оплаты запущен ({PaymentTimeoutMinutes} минут)");
        }
        
        public void SendConfirmation()
        {
            Console.WriteLine($"Отправка подтверждения на {CustomerEmail}");
        }
        
        public void ProcessRefund()
        {
            Console.WriteLine($"Обработка возврата средств для заявки {Id}");
        }
        
        public void DisplayInfo()
        {
            Console.WriteLine($"\nЗаявка #{Id}");
            Console.WriteLine($"Событие: {EventName}");
            Console.WriteLine($"Билетов: {TicketCount}");
            Console.WriteLine($"Сумма: {TotalAmount:C}");
            Console.WriteLine($"Статус: {GetCurrentStatus()}");
            Console.WriteLine($"Создана: {CreatedAt:dd.MM.yyyy HH:mm}");
        }
    }
    
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Система бронирования билетов ===\n");
            
            var booking = new BookingRequest(
                "client@example.com", 
                "Концерт оркестра", 
                2, 
                5000m);
            
            booking.DisplayInfo();
            
            Console.WriteLine("\n1. Отправка заявки клиенту:");
            booking.SendToCustomer();
            booking.DisplayInfo();
            
            Console.WriteLine("\n2. Обработка оплаты:");
            booking.ProcessPayment(5000m);
            booking.DisplayInfo();
            
            Console.WriteLine("\n3. Подтверждение бронирования:");
            booking.ConfirmBooking();
            booking.DisplayInfo();
            
            Console.WriteLine("\n=== Пример отмены заявки ===");
            var booking2 = new BookingRequest(
                "another@example.com",
                "Театральная постановка",
                1,
                2500m);
            
            booking2.DisplayInfo();
            booking2.SendToCustomer();
            
            Console.WriteLine("\nОтмена заявки:");
            booking2.CancelBooking("Изменение планов");
            booking2.DisplayInfo();
        }
    }
}