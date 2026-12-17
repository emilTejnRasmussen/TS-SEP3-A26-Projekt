package dk.kin.eventserver.integration;

import dk.kin.eventserver.integration.config.TestDatabaseConfiguration;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.context.annotation.Import;

@SpringBootTest(properties = {
        "spring.jpa.hibernate.ddl-auto=create-drop",
        "spring.grpc.server.port=0"
})
@Import(TestDatabaseConfiguration.class)
class EventServerApplicationIntegrationTest
{

    @Test
    @DisplayName("Application context loads successfully")
    void contextLoads() {
    }
}