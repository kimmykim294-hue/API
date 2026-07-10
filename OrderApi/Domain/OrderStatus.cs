namespace OrderApi.Domain;

public enum OrderStatus
{
    PENDING = 0,
    ORDER_PLACED = 1,
    PREPARING = 2,
    SHIPMENT = 3,
    COMPLETE = 4,
    DELIVERED_PARTIAL = 5,
    CANCEL = 6,
    REJECT = 7,
    SHIPMENT_PARTIAL = 8,
    AWAITING_SHIPMENT = 100,
    AWAITING_PICKUP = 101,
    DELIVERED = 102
}
