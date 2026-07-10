namespace OrderApi.Dtos;

public class OrderShipmentRoundDto
{
    public int RoundNo { get; set; }

    public DateTime? ShipmentAt { get; set; }

    public DateTime? CompleteAt { get; set; }
}
