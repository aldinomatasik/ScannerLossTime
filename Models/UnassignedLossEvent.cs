namespace LossTimeComponent.Models
{
    public class UnassignedLossEvent
    {
        public int Id { get; set; }
        public string MachineCode { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndDateTime { get; set; }
        public int DurationSeconds { get; set; }
    }
}   