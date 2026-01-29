using System;

namespace App1
{
    public class ActivityListItem
    {
        public int ActivityId { get; set; }
        public int EventId { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public DateTime StartDateTime { get; set; }
        public int DurationMinutes { get; set; }
        public string EventName { get; set; }
        public string DirectionName { get; set; }
        public string CityName { get; set; }
    }
}
