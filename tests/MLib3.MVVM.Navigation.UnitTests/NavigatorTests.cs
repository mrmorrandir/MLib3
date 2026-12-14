using System.ComponentModel;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MLib3.MVVM.Navigation;
using NSubstitute;
using Xunit;

namespace MLib3.MVVM.Navigation.UnitTests;

public class NavigatorTests
{
    private readonly INavigator<IViewModel> _genericNavigator = Substitute.For<INavigator<IViewModel>>();
    private readonly IServiceProvider _serviceProvider = Substitute.For<IServiceProvider>();
    private readonly Navigator _sut;

    public NavigatorTests()
    {
        _sut = new Navigator(_serviceProvider, _genericNavigator);
    }

    [Fact]
    public void Push_ShouldDelegateToGenericNavigator()
    {
        // Arrange
        var vm = Substitute.For<IViewModel>();

        // Act
        _sut.Push(vm);

        // Assert
        _genericNavigator.Received(1).Push(vm);
    }

    [Fact]
    public void Pop_ShouldDelegateToGenericNavigator()
    {
        // Act
        _sut.Pop();

        // Assert
        _genericNavigator.Received(1).Pop();
    }

    [Fact]
    public void Goto_ShouldDelegateToGenericNavigator()
    {
        // Arrange
        var vm = Substitute.For<IViewModel>();

        // Act
        _sut.Goto(vm);

        // Assert
        _genericNavigator.Received(1).Goto(vm);
    }

    [Fact]
    public void Slide_ShouldDelegateToGenericNavigator()
    {
        // Arrange
        var vm = Substitute.For<IViewModel>();

        // Act
        _sut.Slide(vm);

        // Assert
        _genericNavigator.Received(1).Slide(vm);
    }

    [Fact]
    public void PushGeneric_ShouldResolveFromDIAndPush()
    {
        // Arrange
        var vm = Substitute.For<ITestViewModel>();
        _serviceProvider.GetService(typeof(ITestViewModel)).Returns(vm);

        // Act
        var result = _sut.Push<ITestViewModel>();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(vm);
        _genericNavigator.Received(1).Push(vm);
    }

    [Fact]
    public void PushGeneric_ShouldReturnErrorIfNotFoundInDI()
    {
        // Arrange
        _serviceProvider.GetService(typeof(ITestViewModel)).Returns(null);

        // Act
        var result = _sut.Push<ITestViewModel>();

        // Assert
        result.IsFailed.Should().BeTrue();
        _genericNavigator.DidNotReceive().Push(Arg.Any<IViewModel>());
    }

    [Fact]
    public void GotoGeneric_ShouldResolveFromDIAndGoto()
    {
        // Arrange
        var vm = Substitute.For<ITestViewModel>();
        _serviceProvider.GetService(typeof(ITestViewModel)).Returns(vm);

        // Act
        var result = _sut.Goto<ITestViewModel>();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(vm);
        _genericNavigator.Received(1).Goto(vm);
    }

    [Fact]
    public void SlideGeneric_ShouldResolveFromDIAndSlide()
    {
        // Arrange
        var vm = Substitute.For<ITestViewModel>();
        _serviceProvider.GetService(typeof(ITestViewModel)).Returns(vm);

        // Act
        var result = _sut.Slide<ITestViewModel>();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(vm);
        _genericNavigator.Received(1).Slide(vm);
    }

    [Theory]
    [InlineData("Push")]
    [InlineData("Pop")]
    [InlineData("Goto")]
    [InlineData("Slide")]
    [InlineData("PushGeneric")]
    [InlineData("GotoGeneric")]
    [InlineData("SlideGeneric")]
    [InlineData("InnerPush")]
    public void Navigation_ShouldNotifyWithWrapperAsSender_WhenCurrentViewModelChanges(string operation)
    {
        // Arrange
        var serviceProvider = Substitute.For<IServiceProvider>();
        var inner = new Navigator<IViewModel>(NullLogger<Navigator<IViewModel>>.Instance, serviceProvider);
        var navigator = new Navigator(serviceProvider, inner);
        var first = Substitute.For<IViewModel>();
        var second = Substitute.For<ITestViewModel>();
        serviceProvider.GetService(typeof(ITestViewModel)).Returns(second);
        navigator.Push(first);
        navigator.Push(second);
        var notifications = new List<(object? Sender, string? PropertyName, IViewModel Current)>();
        navigator.PropertyChanged += (sender, args) =>
            notifications.Add((sender, args.PropertyName, navigator.CurrentViewModel));

        // Act
        switch (operation)
        {
            case "Push":
                navigator.Push(first);
                break;
            case "Pop":
                navigator.Pop();
                break;
            case "Goto":
                navigator.Goto(first);
                break;
            case "Slide":
                navigator.Slide(first);
                break;
            case "PushGeneric":
                navigator.Push<ITestViewModel>().IsSuccess.Should().BeTrue();
                break;
            case "GotoGeneric":
                navigator.Goto<ITestViewModel>().IsSuccess.Should().BeTrue();
                break;
            case "SlideGeneric":
                navigator.Slide<ITestViewModel>().IsSuccess.Should().BeTrue();
                break;
            case "InnerPush":
                inner.Push(first);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }

        // Assert
        notifications.Should().ContainSingle();
        notifications[0].Sender.Should().BeSameAs(navigator);
        notifications[0].PropertyName.Should().Be(nameof(navigator.CurrentViewModel));
        notifications[0].Current.Should().BeSameAs(operation.EndsWith("Generic") ? second : first);
    }

    [Fact]
    public void PropertyChanged_ShouldPreserveArgumentsAndSubscriptions_WhenHandlersAreRemoved()
    {
        // Arrange
        var navigator = _sut;
        var received = new List<(object? Sender, PropertyChangedEventArgs Args)>();
        PropertyChangedEventHandler handler = (sender, args) => received.Add((sender, args));
        var args = new PropertyChangedEventArgs(string.Empty);
        navigator.PropertyChanged += handler;
        navigator.PropertyChanged += handler;

        // Act
        navigator.PropertyChanged -= handler;
        _genericNavigator.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(_genericNavigator, args);
        navigator.PropertyChanged -= handler;
        _genericNavigator.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(_genericNavigator, args);

        // Assert
        received.Should().ContainSingle();
        received[0].Sender.Should().BeSameAs(navigator);
        received[0].Args.Should().BeSameAs(args);
        _genericNavigator.Received(1).PropertyChanged += Arg.Any<PropertyChangedEventHandler>();
        _genericNavigator.DidNotReceive().PropertyChanged -= Arg.Any<PropertyChangedEventHandler>();
    }

    [Fact]
    public void Dispose_ShouldUnsubscribeWithoutDisposingInnerNavigator_WhenCalledMoreThanOnce()
    {
        // Arrange
        var inner = Substitute.For<INavigator<IViewModel>, IDisposable>();
        var navigator = new Navigator(Substitute.For<IServiceProvider>(), inner);
        var notificationCount = 0;
        navigator.PropertyChanged += (_, _) => notificationCount++;

        // Act
        navigator.Dispose();
        navigator.Dispose();
        inner.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(inner, new PropertyChangedEventArgs(nameof(INavigator.CurrentViewModel)));

        // Assert
        notificationCount.Should().Be(0);
        inner.Received(1).PropertyChanged -= Arg.Any<PropertyChangedEventHandler>();
        ((IDisposable)inner).DidNotReceive().Dispose();
    }

    [Fact]
    public void Dispose_ShouldUnsubscribe_WhenServiceProviderIsDisposed()
    {
        // Arrange
        var inner = Substitute.For<INavigator<IViewModel>>();
        var services = new ServiceCollection();
        services.AddNavigation();
        services.AddSingleton(inner);
        var provider = services.BuildServiceProvider();
        var navigator = provider.GetRequiredService<INavigator>();
        var notificationCount = 0;
        navigator.PropertyChanged += (_, _) => notificationCount++;

        // Act
        provider.Dispose();
        inner.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(inner, new PropertyChangedEventArgs(nameof(INavigator.CurrentViewModel)));

        // Assert
        notificationCount.Should().Be(0);
        inner.Received(1).PropertyChanged -= Arg.Any<PropertyChangedEventHandler>();
    }

    public interface ITestViewModel : IViewModel { }
}
