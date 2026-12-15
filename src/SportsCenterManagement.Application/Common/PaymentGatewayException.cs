namespace SportsCenterManagement.Application.Common;

/// <summary>Cổng thanh toán (payOS) từ chối hoặc trả dữ liệu lỗi — PaymentService đổi thành GATEWAY_ERROR.</summary>
public sealed class PaymentGatewayException(string message) : Exception(message);
