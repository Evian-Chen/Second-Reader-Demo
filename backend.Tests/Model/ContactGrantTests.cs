using backend.Model;
using Xunit;

namespace backend.Tests.Model;

public class ContactGrantTests
{
    [Fact]
    public void Order_is_symmetric_and_puts_smaller_id_first()
    {
        var x = Guid.NewGuid();
        var y = Guid.NewGuid();
        var (a1, b1) = ContactGrant.Order(x, y);
        var (a2, b2) = ContactGrant.Order(y, x);
        Assert.Equal((a1, b1), (a2, b2));
        Assert.True(a1.CompareTo(b1) <= 0);
    }
}
