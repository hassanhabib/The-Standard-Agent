# The Standard

The Standard is a software engineering standard by Hassan Habib. It splits every system into
brokers, which reach the outside world, services, which hold the business logic, and exposers,
which present it. Flow always moves forward: exposers call services, services call brokers.
