using System;
using System.Collections.Generic;

namespace HotelBookingSystem
{
    public enum BookingState
    {
        Idle,
        RoomSelected,
        BookingConfirmed,
        Paid,
        BookingCompleted,
        BookingCancelled
    }

    public class HotelBooking
    {
        public string BookingId { get; private set; }
        public string RoomNumber { get; private set; }
        public DateTime CheckInDate { get; private set; }
        public DateTime CheckOutDate { get; private set; }
        public decimal TotalPrice { get; private set; }
        public decimal Discount { get; private set; }
        public BookingState CurrentState { get; private set; }
        public List<BookingHistoryEntry> History { get; private set; }
        
        public abstract class BookingStateBase
        {
            protected HotelBooking Context;
            
            public void SetContext(HotelBooking context)
            {
                Context = context;
            }
            
            public abstract bool CanSelectRoom(string roomNumber);
            public abstract bool CanConfirmBooking();
            public abstract bool CanProcessPayment(decimal amount);
            public abstract bool CanCancelBooking();
            public abstract bool CanCompleteBooking();
            public abstract bool CanChangeRoom(string newRoomNumber);
        }
        
        private class IdleState : BookingStateBase
        {
            public override bool CanSelectRoom(string roomNumber) => true;
            public override bool CanConfirmBooking() => false;
            public override bool CanProcessPayment(decimal amount) => false;
            public override bool CanCancelBooking() => false;
            public override bool CanCompleteBooking() => false;
            public override bool CanChangeRoom(string newRoomNumber) => false;
        }
        
        private class RoomSelectedState : BookingStateBase
        {
            public override bool CanSelectRoom(string roomNumber) => true;
            public override bool CanConfirmBooking() => true;
            public override bool CanProcessPayment(decimal amount) => false;
            public override bool CanCancelBooking() => true;
            public override bool CanCompleteBooking() => false;
            public override bool CanChangeRoom(string newRoomNumber) => true;
        }
        
        private class BookingConfirmedState : BookingStateBase
        {
            public override bool CanSelectRoom(string roomNumber) => false;
            public override bool CanConfirmBooking() => false;
            public override bool CanProcessPayment(decimal amount) => true;
            public override bool CanCancelBooking() => true;
            public override bool CanCompleteBooking() => false;
            public override bool CanChangeRoom(string newRoomNumber) => false;
        }
        
        private class PaidState : BookingStateBase
        {
            public override bool CanSelectRoom(string roomNumber) => false;
            public override bool CanConfirmBooking() => false;
            public override bool CanProcessPayment(decimal amount) => false;
            public override bool CanCancelBooking() => true;
            public override bool CanCompleteBooking() => true;
            public override bool CanChangeRoom(string newRoomNumber) => false;
        }
        
        private BookingStateBase _currentStateObject;
        
        public HotelBooking()
        {
            BookingId = Guid.NewGuid().ToString();
            CurrentState = BookingState.Idle;
            History = new List<BookingHistoryEntry>();
            _currentStateObject = new IdleState();
            _currentStateObject.SetContext(this);
            AddHistoryEntry("Бронирование создано", BookingState.Idle);
        }
        
        public bool SelectRoom(string roomNumber, DateTime checkIn, DateTime checkOut, decimal price)
        {
            if (!_currentStateObject.CanSelectRoom(roomNumber))
            {
                AddHistoryEntry($"Не удалось выбрать номер {roomNumber}", CurrentState);
                return false;
            }
            
            RoomNumber = roomNumber;
            CheckInDate = checkIn;
            CheckOutDate = checkOut;
            TotalPrice = price;
            
            TransitionToState(BookingState.RoomSelected);
            AddHistoryEntry($"Выбран номер {roomNumber} с {checkIn:dd.MM.yyyy} по {checkOut:dd.MM.yyyy}", 
                          BookingState.RoomSelected);
            
            return true;
        }
        
        public bool ChangeRoom(string newRoomNumber, decimal newPrice)
        {
            if (!_currentStateObject.CanChangeRoom(newRoomNumber))
            {
                AddHistoryEntry($"Не удалось изменить номер на {newRoomNumber}", CurrentState);
                return false;
            }
            
            string oldRoom = RoomNumber;
            RoomNumber = newRoomNumber;
            TotalPrice = newPrice;
            
            AddHistoryEntry($"Номер изменен с {oldRoom} на {newRoomNumber}. Новая цена: {newPrice:C}", 
                          CurrentState);
            
            return true;
        }
        
        public bool ConfirmBooking()
        {
            if (!_currentStateObject.CanConfirmBooking())
            {
                AddHistoryEntry("Не удалось подтвердить бронирование", CurrentState);
                return false;
            }
            
            Discount = CalculateDiscount();
            TotalPrice -= Discount;
            
            TransitionToState(BookingState.BookingConfirmed);
            AddHistoryEntry($"Бронирование подтверждено. Скидка: {Discount:C}. Итоговая цена: {TotalPrice:C}", 
                          BookingState.BookingConfirmed);
            
            return true;
        }
        
        public bool ProcessPayment(decimal amount, string paymentMethod)
        {
            if (!_currentStateObject.CanProcessPayment(amount))
            {
                AddHistoryEntry($"Не удалось обработать платеж на сумму {amount:C}", CurrentState);
                return false;
            }
            
            if (amount < TotalPrice)
            {
                AddHistoryEntry($"Сумма платежа {amount:C} меньше требуемой {TotalPrice:C}", CurrentState);
                return false;
            }
            
            bool paymentSuccessful = ProcessPaymentWithGateway(amount, paymentMethod);
            
            if (paymentSuccessful)
            {
                TransitionToState(BookingState.Paid);
                AddHistoryEntry($"Оплата на сумму {amount:C} успешно обработана. Способ оплаты: {paymentMethod}", 
                              BookingState.Paid);
                return true;
            }
            else
            {
                AddHistoryEntry($"Ошибка при обработке платежа на сумму {amount:C}", CurrentState);
                return false;
            }
        }
        
        public bool CompleteBooking()
        {
            if (!_currentStateObject.CanCompleteBooking())
            {
                AddHistoryEntry("Не удалось завершить бронирование", CurrentState);
                return false;
            }
            
            TransitionToState(BookingState.BookingCompleted);
            AddHistoryEntry("Бронирование успешно завершено", BookingState.BookingCompleted);
            
            SendConfirmationEmail();
            
            return true;
        }
        
        public bool CancelBooking(string reason)
        {
            if (!_currentStateObject.CanCancelBooking())
            {
                AddHistoryEntry("Не удалось отменить бронирование", CurrentState);
                return false;
            }
            
            TransitionToState(BookingState.BookingCancelled);
            
            if (CurrentState == BookingState.Paid)
            {
                ProcessRefund();
                AddHistoryEntry($"Бронирование отменено с возвратом средств. Причина: {reason}", 
                              BookingState.BookingCancelled);
            }
            else
            {
                AddHistoryEntry($"Бронирование отменено. Причина: {reason}", 
                              BookingState.BookingCancelled);
            }
            
            return true;
        }
        
        private void TransitionToState(BookingState newState)
        {
            CurrentState = newState;
            
            _currentStateObject = newState switch
            {
                BookingState.Idle => new IdleState(),
                BookingState.RoomSelected => new RoomSelectedState(),
                BookingState.BookingConfirmed => new BookingConfirmedState(),
                BookingState.Paid => new PaidState(),
                _ => _currentStateObject
            };
            
            _currentStateObject.SetContext(this);
        }
        
        private decimal CalculateDiscount()
        {
            decimal discount = 0;
            
            TimeSpan daysUntilCheckIn = CheckInDate - DateTime.Now;
            if (daysUntilCheckIn.TotalDays > 30)
            {
                discount += TotalPrice * 0.10m;
            }
            
            int nights = (CheckOutDate - CheckInDate).Days;
            if (nights >= 7)
            {
                discount += TotalPrice * 0.05m;
            }
            
            decimal maxDiscount = TotalPrice * 0.20m;
            return Math.Min(discount, maxDiscount);
        }
        
        private bool ProcessPaymentWithGateway(decimal amount, string paymentMethod)
        {
            Console.WriteLine($"Обработка платежа {amount:C} через {paymentMethod}...");
            return true;
        }
        
        private void ProcessRefund()
        {
            Console.WriteLine($"Возврат средств для бронирования {BookingId}...");
        }
        
        private void SendConfirmationEmail()
        {
            Console.WriteLine($"Отправка подтверждения для бронирования {BookingId}...");
        }
        
        private void AddHistoryEntry(string description, BookingState state)
        {
            History.Add(new BookingHistoryEntry
            {
                Timestamp = DateTime.Now,
                Description = description,
                State = state
            });
        }
        
        public void SaveHistoryToFile(string filePath)
        {
            using (var writer = new System.IO.StreamWriter(filePath))
            {
                writer.WriteLine($"История бронирования: {BookingId}");
                writer.WriteLine($"Номер: {RoomNumber}");
                writer.WriteLine($"Заезд: {CheckInDate:dd.MM.yyyy}, Выезд: {CheckOutDate:dd.MM.yyyy}");
                writer.WriteLine($"Цена: {TotalPrice:C}, Скидка: {Discount:C}");
                writer.WriteLine();
                writer.WriteLine("События:");
                
                foreach (var entry in History)
                {
                    writer.WriteLine($"{entry.Timestamp:dd.MM.yyyy HH:mm} - [{entry.State}] {entry.Description}");
                }
            }
        }
    }
    
    public class BookingHistoryEntry
    {
        public DateTime Timestamp { get; set; }
        public string Description { get; set; }
        public BookingState State { get; set; }
    }
    
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Система бронирования номеров в гостинице ===");
            
            var booking = new HotelBooking();
            
            bool success = booking.SelectRoom("101", 
                DateTime.Now.AddDays(14), 
                DateTime.Now.AddDays(21), 
                1000m);
            
            if (success)
                Console.WriteLine("Номер выбран успешно");
            

            booking.ChangeRoom("102", 1200m);
            Console.WriteLine("Номер изменен");
            

            booking.ConfirmBooking();
            Console.WriteLine("Бронирование подтверждено");
            

            booking.ProcessPayment(booking.TotalPrice, "Credit Card");
            Console.WriteLine("Оплата обработана");
            

            booking.CompleteBooking();
            Console.WriteLine("Бронирование завершено");
            

            booking.SaveHistoryToFile($"booking_{booking.BookingId}.txt");
            Console.WriteLine($"История сохранена в файл booking_{booking.BookingId}.txt");
            

            Console.WriteLine("\n=== Пример отмены ===");
            var booking2 = new HotelBooking();
            booking2.SelectRoom("201", 
                DateTime.Now.AddDays(7), 
                DateTime.Now.AddDays(10), 
                800m);
            booking2.CancelBooking("Планы изменились");
            Console.WriteLine("Бронирование отменено");
        }
    }
}